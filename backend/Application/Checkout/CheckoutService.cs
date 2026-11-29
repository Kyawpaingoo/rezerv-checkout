using Application.Abstractions;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging;
using System;


namespace Application.Checkout;

public class CheckoutService(ICustomerRepository customerRepo, IProductRepository productRepo, 
    ICustomerCardRepository customerCardRepo, ITransactionRepository transactionRepo, 
    IDistributedLock distributedLockRepo, IPaymentGateway paymentGateway, InvoiceNumberGenerator invoiceNumberGenerator, 
    TimeProvider timeProvider, ILogger<CheckoutService> logger)
{
    private static readonly TimeSpan LockDuration = TimeSpan.FromSeconds(60);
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

        var transaction = new Transaction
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
            
        var transactionResult = await transactionRepo.TryAddAsync(transaction, ct);
        if(!transactionResult)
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

        if(result.PaymentToken is null || result.RedirectUrl is null)
        {
            await MarkGatewayErrorAsync(transaction.Id);
           
            throw new PaymentGatewayException("2C2P reported success without a payment token or webPaymentUrl.");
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
        if (existing.Status == TransactionStatus.Pending && existing.RedirectUrl is null)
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
