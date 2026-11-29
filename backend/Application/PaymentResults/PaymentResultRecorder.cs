using Application.Abstractions;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Application.PaymentResults;

// Applies a verified PaymentResult (backend notification or Payment Inquiry) to its transaction.
// Every step is idempotent on its own (conditional UPDATE, unique card index), so a repeated or
// parallel result, or a retry after a crash halfway, never pays twice or saves a card twice.
public class PaymentResultRecorder(
    ITransactionRepository transactionRepository,
    ICustomerCardRepository customerCardRepository,
    ICacheService cache,
    TimeProvider timeProvider,
    ILogger<PaymentResultRecorder> logger)
{
    private const string MismatchCode = "MISMATCH";
    private const string MismatchDescription = "Amount or currency mismatch";

    public async Task RecordAsync(Transaction transaction, PaymentResult result, CancellationToken ct)
    {
        if (!MatchesTransaction(result, transaction))
        {
            await RecordMismatchAsync(transaction, result, ct);
            return;
        }

        switch (result.Outcome)
        {
            case PaymentOutcome.Pending:
                // Not final yet: leave the row Pending so a later Succeeded or Failed can still apply.
                logger.LogInformation("Transaction {InvoiceNo} is still pending at the provider ({RespCode})",
                    transaction.InvoiceNo, result.RespCode);
                return;

            case PaymentOutcome.Failed:
                await RecordFailureAsync(transaction, result, ct);
                return;

            case PaymentOutcome.Succeeded:
                if (await RecordSuccessAsync(transaction, result, ct))
                {
                    await SaveCardAsync(transaction, result, ct);
                }
                return;
        }
    }

    // decimal equality ignores trailing zeros, so the provider's 25.00000 equals our stored 25.00.
    private static bool MatchesTransaction(PaymentResult result, Transaction transaction) =>
        result.Amount == transaction.Amount
        && string.Equals(result.Currency, transaction.Currency, StringComparison.Ordinal);

    private async Task RecordMismatchAsync(Transaction transaction, PaymentResult result, CancellationToken ct)
    {
        logger.LogError(
            "Payment result for {InvoiceNo} reports {ReportedAmount} {ReportedCurrency}, expected {Amount} {Currency}",
            transaction.InvoiceNo, result.Amount, result.Currency, transaction.Amount, transaction.Currency);

        await transactionRepository.MarkFailedIfPendingAsync(transaction.Id, MismatchCode, MismatchDescription, ct);
    }

    private async Task RecordFailureAsync(Transaction transaction, PaymentResult result, CancellationToken ct)
    {
        var updated = await transactionRepository.MarkFailedIfPendingAsync(
            transaction.Id, result.RespCode, result.RespDesc, ct);

        LogOutcome(transaction.InvoiceNo, updated, TransactionStatus.Failed);
    }

    // True when the transaction is Succeeded, whether this result or an earlier copy set it.
    private async Task<bool> RecordSuccessAsync(Transaction transaction, PaymentResult result, CancellationToken ct)
    {
        var paidAt = timeProvider.GetUtcNow().UtcDateTime;
        var updated = await transactionRepository.MarkSucceedIfPendingAsync(transaction.Id, result, paidAt, ct);

        LogOutcome(transaction.InvoiceNo, updated, TransactionStatus.Succeeded);

        // A duplicate of a success still goes on to save the card, in case the first copy failed
        // between the status update and the card insert.
        return updated || transaction.Status == TransactionStatus.Succeeded;
    }

    private async Task SaveCardAsync(Transaction transaction, PaymentResult result, CancellationToken ct)
    {
        // A saved-card payment was charged with a card we already have, even if the result echoes a
        // token back. Only a new-card payment (Recurring, "save card" ticked) saves a card.
        if (transaction.CustomerCardId is not null)
        {
            return;
        }

        // Only a card payment with "save card" ticked carries a token. IsNullOrEmpty because a
        // provider may send "" instead of leaving the field out.
        if (string.IsNullOrEmpty(result.CustomerToken) || string.IsNullOrEmpty(result.MaskedCardNo))
        {
            return;
        }

        var cardId = await AddOrFindCardAsync(transaction.CustomerId, result.CustomerToken, result.MaskedCardNo, ct);

        // The row was inserted before the card existed, so link it now. Conditional on "no card yet", so
        // two copies of this result arriving together link it once.
        if (await transactionRepository.LinkCardIfUnsetAsync(transaction.Id, cardId, ct))
        {
            logger.LogInformation("Transaction {InvoiceNo} linked to card {CardId}", transaction.InvoiceNo, cardId);
        }
    }

    private async Task<int> AddOrFindCardAsync(int customerId, string customerToken, string maskedCardNo, CancellationToken ct)
    {
        var card = new CustomerCard
        {
            CustomerId = customerId,
            CustomerToken = customerToken,
            MaskedCardNo = maskedCardNo,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
        };

        if (await customerCardRepository.AddAsync(card, ct))
        {
            // The cached card list for this customer doesn't include the new card yet.
            await cache.RemoveAsync(LookupCache.CustomerCardsKey(customerId), ct);

            // The masked number only: the customer token is a credential and is never logged.
            logger.LogInformation("Saved card {MaskedCardNo} for customer {CustomerId}", maskedCardNo, customerId);
            return card.Id;
        }

        // Already saved: by an earlier copy of this result, or by an earlier payment with the same card.
        return await customerCardRepository.GetIdByTokenAsync(customerId, customerToken, ct)
            ?? throw new InvalidOperationException(
                $"Card of customer {customerId} was rejected as a duplicate but could not be found.");
    }

    private void LogOutcome(string invoiceNo, bool updated, TransactionStatus newStatus)
    {
        if (updated)
        {
            logger.LogInformation("Transaction {InvoiceNo} marked {Status}", invoiceNo, newStatus);
            return;
        }

        logger.LogInformation("Transaction {InvoiceNo} was already final; payment result ignored", invoiceNo);
    }
}
