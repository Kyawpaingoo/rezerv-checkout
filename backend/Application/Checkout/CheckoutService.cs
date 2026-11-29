using Application.Abstractions;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging;
using System;


namespace Application.Checkout;

public class CheckoutService(ICustomerRepository customerRepo, IProductRepository productRepo, 
    ICustomerCardRepository customerCardRepo, ITransactionRepository transactionRepo, 
    IDistributedLock distributedLockRepo, IPaymentGateway paymentGateway, SavedCardPayment savedCardPayment,
    InvoiceNumberGenerator invoiceNumberGenerator, TimeProvider timeProvider, ILogger<CheckoutService> logger)
{
    // Longer than the slowest checkout: a saved card makes three 2C2P calls in a row (Payment Token,
    // Do Payment, Payment Inquiry), each with a 30 s HttpClient timeout.
    private static readonly TimeSpan LockDuration = TimeSpan.FromSeconds(120);
    private const int MaxInvoiceNumberAttempts = 3;
    private const string GatewayErrorCode = "GW_ERROR";
    private const string GatewayErrorDescription = "Payment provider unavailable";

    public async Task<CheckoutResponse> CheckoutAsync(CheckoutRequest request, string idempotencyKey, CancellationToken ct)
    {
        EnsureValidKey(idempotencyKey);

        var existing = await transactionRepo.GetByIdempotencyKeyAsync(idempotencyKey, ct);

        if (existing is not null)
        {
            return Replay(existing);
        }

        var order = await ValidateAsync(request, ct);

        await using var checkout = await distributedLockRepo.TryAcquireAsync($"checkout-lock:{idempotencyKey}", LockDuration, ct);

        if(checkout is null)
        {
            throw new CheckoutInProgressException();
        }

        existing = await transactionRepo.GetByIdempotencyKeyAsync(idempotencyKey, ct);

        if (existing is not null)
        {
            return Replay(existing);
        }

        var transaction = await InsertPendingTransactionAsync(order, idempotencyKey, ct);
        if (transaction is null)
        {
            // Only possible when the Redis lock didn't hold (Redis down or lock expired): the unique index picked the winner.
            logger.LogWarning("Idempotency-Key {IdempotencyKey} was inserted by another request; the lock did not hold",
                idempotencyKey);
            var existingTransaction = await transactionRepo.GetByIdempotencyKeyAsync(idempotencyKey, ct);
            return Replay(existingTransaction!);
        }

        logger.LogInformation("Created transaction {InvoiceNo} for Idempotency-Key {IdempotencyKey}",
            transaction.InvoiceNo, idempotencyKey);

        return await RequestPaymentSessionAsync(transaction, order);
    }

    // Returns null when another request already inserted this Idempotency-Key. A clash on invoiceNo
    // (two checkouts in the same second drawing the same random digits) is retried with a new number.
    // That is safe because nothing has been sent to 2C2P yet.
    private async Task<Transaction?> InsertPendingTransactionAsync(
        CheckoutOrder order, string idempotencyKey, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxInvoiceNumberAttempts; attempt++)
        {
            var transaction = NewPendingTransaction(order, idempotencyKey);
            var result = await transactionRepo.TryAddAsync(transaction, ct);

            if (result == TransactionInsertResult.Inserted)
            {
                return transaction;
            }

            if (result == TransactionInsertResult.DuplicateIdempotencyKey)
            {
                return null;
            }

            logger.LogWarning("Invoice number {InvoiceNo} is already taken (attempt {Attempt}); generating another",
                transaction.InvoiceNo, attempt);
        }

        // A million random numbers per second make this practically impossible; if it happens, it's a bug (500).
        throw new InvalidOperationException(
            $"No unique invoice number after {MaxInvoiceNumberAttempts} attempts.");
    }

    private Transaction NewPendingTransaction(CheckoutOrder order, string idempotencyKey) => new()
    {
        CustomerId = order.Customer.Id,
        ProductId = order.Product.Id,
        CustomerCardId = order.Card?.Id,
        InvoiceNo = invoiceNumberGenerator.Generate(),
        IdempotencyKey = idempotencyKey,
        Amount = order.Product.Price,
        Currency = order.Product.Currency,
        Status = TransactionStatus.Pending,
        PaymentProvider = paymentGateway.ProviderName,
        CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
    };

    private async Task<CheckoutResponse> RequestPaymentSessionAsync(Transaction transaction, CheckoutOrder order)
    {
        var sessionRequest = new PaymentSessionRequest(
            InvoiceNo: transaction.InvoiceNo,
            Description: order.Product.Name,
            Amount: transaction.Amount,
            Currency: transaction.Currency,
            Mode: ChooseMode(order.Product, order.Card),
            SavedCardToken: order.Card?.CustomerToken
        );

        var result = await CreatePaymentSessionAsync(transaction.Id, sessionRequest);

        if(!result.IsSuccess)
        {
            await transactionRepo.MarkFailedIfPendingAsync(transaction.Id, result.RespCode, result.RespDesc, CancellationToken.None);
            
            return new CheckoutResponse(transaction.InvoiceNo, TransactionStatus.Failed, null);
        }

        if (result.PaymentToken is null)
        {
            await MarkGatewayErrorAsync(transaction.Id);

            throw new PaymentGatewayException("2C2P reported success without a payment token.");
        }

        if (order.Card is not null)
        {
            return await savedCardPayment.PayAsync(transaction, result.PaymentToken, order.Card);
        }

        if (result.RedirectUrl is null)
        {
            await MarkGatewayErrorAsync(transaction.Id);

            throw new PaymentGatewayException("2C2P reported success without a webPaymentUrl.");
        }

        await transactionRepo.SetPaymentSessionAsync(transaction.Id, result.PaymentToken, result.RedirectUrl, CancellationToken.None);

        return new CheckoutResponse(transaction.InvoiceNo, TransactionStatus.Pending, result.RedirectUrl);

    }

    private async Task<PaymentSessionResult> CreatePaymentSessionAsync(long transactionId, PaymentSessionRequest request)
    {
        try
        {
            var result = await paymentGateway.CreatePaymentSessionAsync(request, CancellationToken.None);
            return result;
        }
        catch (PaymentGatewayException)
        {
            await MarkGatewayErrorAsync(transactionId);
            throw;
        }
    }


    private async Task <CheckoutOrder> ValidateAsync(CheckoutRequest request, CancellationToken ct)
    {
        Customer? customer = await customerRepo.GetByIdAsync(request.CustomerId, ct);

        if(customer is null)
        {
            throw new CheckoutValidationException($"Customer {request.CustomerId} does not exist.");
        }

        Product? product = await productRepo.GetByIdAsync(request.ProductId, ct);

        if(product is null)
        {
            throw new CheckoutValidationException($"Product {request.ProductId} does not exist.");
        }

        CustomerCard? card = await GetSavedCardAsync(request, ct);

        return new CheckoutOrder(customer, product, card);
    }

    private async Task<CustomerCard?> GetSavedCardAsync(CheckoutRequest request, CancellationToken ct)
    {
        if(request.CustomerCardId is not int cardId)
        {
            return null;
        }

        CustomerCard? card = await customerCardRepo.GetForCustomerAsync(cardId, request.CustomerId, ct);

        if (card is null)
        {
            throw new CheckoutValidationException($"Customer card {cardId} does not exist for customer {request.CustomerId}.");
        }

        return card;
    }

    private static void EnsureValidKey(string idempotencyKey)
    {
        if(!Guid.TryParse(idempotencyKey, out _))
        {
            throw new CheckoutValidationException("Idempotency-Key must be a UUID.");
        }
    }

    private CheckoutResponse Replay(Transaction existing)
    {
        // Checkout saves the payment token once 2C2P has answered (with the hosted-page URL, or after
        // Do Payment for a saved card). Until then the original response isn't known yet. A saved-card
        // payment can end Pending without any redirect, so the token is the marker, not RedirectUrl.
        if (existing.Status == TransactionStatus.Pending && existing.PaymentToken is null)
        {
            throw new CheckoutInProgressException();
        }

        logger.LogInformation("Replaying checkout {InvoiceNo} ({Status}) for Idempotency-Key {IdempotencyKey}",
            existing.InvoiceNo, existing.Status, existing.IdempotencyKey);

        return CheckoutResponse.From(existing);
    }

    private static PaymentSessionMode ChooseMode(Product product, CustomerCard? card)
    {
        return card is not null ? PaymentSessionMode.SavedCard : product.PaymentType switch
        {
            PaymentType.OneTime => PaymentSessionMode.AnyMethod,
            PaymentType.Recurring => PaymentSessionMode.CardWithSaveOption,
            _ => throw new InvalidOperationException("Unsupported payment type.")
        };
    }

    private Task MarkGatewayErrorAsync(long transactionId) =>
    transactionRepo.MarkFailedIfPendingAsync(
        transactionId, GatewayErrorCode, GatewayErrorDescription, CancellationToken.None);

}
