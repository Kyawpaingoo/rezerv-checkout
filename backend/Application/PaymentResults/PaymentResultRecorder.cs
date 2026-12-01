using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Application.PaymentResults;

// Applies verified payment results to transactions; every step is idempotent.
public class PaymentResultRecorder : IPaymentResultRecorder
{
    private const string MismatchCode = "MISMATCH";
    private const string MismatchDescription = "Amount or currency mismatch";

    private readonly ITransactionRepository _transactionRepository;
    private readonly ICustomerCardRepository _customerCardRepository;
    private readonly ICacheService _cache;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PaymentResultRecorder> _logger;

    public PaymentResultRecorder(
        ITransactionRepository transactionRepository,
        ICustomerCardRepository customerCardRepository,
        ICacheService cache,
        TimeProvider timeProvider,
        ILogger<PaymentResultRecorder> logger)
    {
        _transactionRepository = transactionRepository;
        _customerCardRepository = customerCardRepository;
        _cache = cache;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    // Records a verified result on its transaction.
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
                // Not final yet: leave it Pending.
                _logger.LogInformation("Transaction {InvoiceNo} is still pending at the provider ({RespCode})",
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

    #region Private Methods
    // Checks the result's amount and currency match the transaction.
    private static bool MatchesTransaction(PaymentResult result, Transaction transaction) =>
        result.Amount == transaction.Amount
        && string.Equals(result.Currency, transaction.Currency, StringComparison.Ordinal);

    // Marks the transaction failed when amount or currency differ.
    private async Task RecordMismatchAsync(Transaction transaction, PaymentResult result, CancellationToken ct)
    {
        _logger.LogError(
            "Payment result for {InvoiceNo} reports {ReportedAmount} {ReportedCurrency}, expected {Amount} {Currency}",
            transaction.InvoiceNo, result.Amount, result.Currency, transaction.Amount, transaction.Currency);

        await _transactionRepository.MarkFailedIfPendingAsync(transaction.Id, MismatchCode, MismatchDescription, ct);
    }

    // Marks the transaction Failed.
    private async Task RecordFailureAsync(Transaction transaction, PaymentResult result, CancellationToken ct)
    {
        var updated = await _transactionRepository.MarkFailedIfPendingAsync(
            transaction.Id, result.RespCode, result.RespDesc, ct);

        LogOutcome(transaction.InvoiceNo, updated, TransactionStatus.Failed);
    }

    // Marks the transaction Succeeded; true if it is now Succeeded.
    private async Task<bool> RecordSuccessAsync(Transaction transaction, PaymentResult result, CancellationToken ct)
    {
        var paidAt = _timeProvider.GetUtcNow().UtcDateTime;
        var updated = await _transactionRepository.MarkSucceedIfPendingAsync(transaction.Id, result, paidAt, ct);

        LogOutcome(transaction.InvoiceNo, updated, TransactionStatus.Succeeded);

        // A duplicate success still saves the card, in case the first one failed midway.
        return updated || transaction.Status == TransactionStatus.Succeeded;
    }

    // Saves the card for future payments when requested.
    private async Task SaveCardAsync(Transaction transaction, PaymentResult result, CancellationToken ct)
    {
        // Paid with a saved card: nothing new to save.
        if (transaction.CustomerCardId is not null)
        {
            return;
        }

        // No token means the customer did not choose to save the card.
        if (string.IsNullOrEmpty(result.CustomerToken) || string.IsNullOrEmpty(result.MaskedCardNo))
        {
            return;
        }

        var cardId = await AddOrFindCardAsync(transaction.CustomerId, result.CustomerToken, result.MaskedCardNo, ct);

        // Link the new card to the transaction once.
        if (await _transactionRepository.LinkCardIfUnsetAsync(transaction.Id, cardId, ct))
        {
            _logger.LogInformation("Transaction {InvoiceNo} linked to card {CardId}", transaction.InvoiceNo, cardId);
        }
    }

    // Inserts the card, or finds the existing one; returns its id.
    private async Task<int> AddOrFindCardAsync(int customerId, string customerToken, string maskedCardNo, CancellationToken ct)
    {
        var card = new CustomerCard
        {
            CustomerId = customerId,
            CustomerToken = customerToken,
            MaskedCardNo = maskedCardNo,
            CreatedAt = _timeProvider.GetUtcNow().UtcDateTime,
        };

        if (await _customerCardRepository.InsertAsync(card, ct))
        {
            // Clear the stale cached card list.
            await _cache.RemoveAsync(LookupCache.CustomerCardsKey(customerId), ct);

            // Never log the customer token.
            _logger.LogInformation("Saved card {MaskedCardNo} for customer {CustomerId}", maskedCardNo, customerId);
            return card.Id;
        }

        // Already saved earlier: look up its id.
        return await _customerCardRepository.GetIdByTokenAsync(customerId, customerToken, ct)
            ?? throw new InvalidOperationException(
                $"Card of customer {customerId} was rejected as a duplicate but could not be found.");
    }

    // Logs whether the status changed.
    private void LogOutcome(string invoiceNo, bool updated, TransactionStatus newStatus)
    {
        if (updated)
        {
            _logger.LogInformation("Transaction {InvoiceNo} marked {Status}", invoiceNo, newStatus);
            return;
        }

        _logger.LogInformation("Transaction {InvoiceNo} was already final; payment result ignored", invoiceNo);
    }
    #endregion
}
