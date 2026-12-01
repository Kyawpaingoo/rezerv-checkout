using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Application.Checkout;

// Validates a checkout, saves a Pending transaction and starts the 2C2P payment.
public class CheckoutService : ICheckoutService
{
    // Longer than the slowest checkout (three 2C2P calls for a saved card).
    private static readonly TimeSpan LockDuration = TimeSpan.FromSeconds(120);
    private const int MaxInvoiceNumberAttempts = 3;
    private const string GatewayErrorCode = "GW_ERROR";
    private const string GatewayErrorDescription = "Payment provider unavailable";

    private readonly ICustomerRepository _customerRepository;
    private readonly IProductRepository _productRepository;
    private readonly ICustomerCardRepository _customerCardRepository;
    private readonly ITransactionRepository _transactionRepository;
    private readonly IDistributedLock _distributedLock;
    private readonly IPaymentGateway _paymentGateway;
    private readonly ISavedCardPayment _savedCardPayment;
    private readonly InvoiceNumberGenerator _invoiceNumberGenerator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CheckoutService> _logger;

    public CheckoutService(
        ICustomerRepository customerRepository,
        IProductRepository productRepository,
        ICustomerCardRepository customerCardRepository,
        ITransactionRepository transactionRepository,
        IDistributedLock distributedLock,
        IPaymentGateway paymentGateway,
        ISavedCardPayment savedCardPayment,
        InvoiceNumberGenerator invoiceNumberGenerator,
        TimeProvider timeProvider,
        ILogger<CheckoutService> logger)
    {
        _customerRepository = customerRepository;
        _productRepository = productRepository;
        _customerCardRepository = customerCardRepository;
        _transactionRepository = transactionRepository;
        _distributedLock = distributedLock;
        _paymentGateway = paymentGateway;
        _savedCardPayment = savedCardPayment;
        _invoiceNumberGenerator = invoiceNumberGenerator;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    // Runs a checkout once per idempotency key.
    public async Task<CheckoutResponse> CheckoutAsync(CheckoutRequest request, string idempotencyKey, CancellationToken ct)
    {
        EnsureValidKey(idempotencyKey);

        var existing = await _transactionRepository.GetByIdempotencyKeyAsync(idempotencyKey, ct);

        if (existing is not null)
        {
            return ReturnExistingCheckout(existing);
        }

        var order = await ValidateAsync(request, ct);

        await using var checkout = await _distributedLock.AcquireAsync($"checkout-lock:{idempotencyKey}", LockDuration, ct);

        if (checkout is null)
        {
            throw new CheckoutInProgressException();
        }

        existing = await _transactionRepository.GetByIdempotencyKeyAsync(idempotencyKey, ct);

        if (existing is not null)
        {
            return ReturnExistingCheckout(existing);
        }

        var transaction = await InsertPendingTransactionAsync(order, idempotencyKey, ct);
        if (transaction is null)
        {
            // Lock did not hold; the unique index picked the winner.
            _logger.LogWarning("Idempotency-Key {IdempotencyKey} was inserted by another request; the lock did not hold",
                idempotencyKey);
            var existingTransaction = await _transactionRepository.GetByIdempotencyKeyAsync(idempotencyKey, ct);
            return ReturnExistingCheckout(existingTransaction!);
        }

        _logger.LogInformation("Created transaction {InvoiceNo} for Idempotency-Key {IdempotencyKey}",
            transaction.InvoiceNo, idempotencyKey);

        CheckoutResponse checkoutResponse = await RequestPaymentSessionAsync(transaction, order);

        return checkoutResponse;
    }

    #region Private Methods
    // Throws if the idempotency key is not a UUID.
    private static void EnsureValidKey(string idempotencyKey)
    {
        if (!Guid.TryParse(idempotencyKey, out _))
        {
            throw new CheckoutValidationException("Idempotency-Key must be a UUID.");
        }
    }

    // Replays the response of an earlier checkout.
    private CheckoutResponse ReturnExistingCheckout(Transaction existing)
    {
        // No payment token yet means the first request has not finished.
        if (existing.Status == TransactionStatus.Pending && existing.PaymentToken is null)
        {
            throw new CheckoutInProgressException();
        }

        _logger.LogInformation("Returning existing checkout {InvoiceNo} ({Status}) for Idempotency-Key {IdempotencyKey}",
            existing.InvoiceNo, existing.Status, existing.IdempotencyKey);

        return CheckoutResponse.From(existing);
    }

    // Loads the customer, product and optional card, or throws.
    private async Task<CheckoutOrder> ValidateAsync(CheckoutRequest request, CancellationToken ct)
    {
        Customer? customer = await _customerRepository.GetByIdAsync(request.CustomerId, ct);

        if (customer is null)
        {
            throw new CheckoutValidationException($"Customer {request.CustomerId} does not exist.");
        }

        Product? product = await _productRepository.GetByIdAsync(request.ProductId, ct);

        if (product is null)
        {
            throw new CheckoutValidationException($"Product {request.ProductId} does not exist.");
        }

        CustomerCard? card = await GetSavedCardAsync(request, ct);

        return new CheckoutOrder(customer, product, card);
    }

    // Loads the requested saved card if it belongs to the customer.
    private async Task<CustomerCard?> GetSavedCardAsync(CheckoutRequest request, CancellationToken ct)
    {
        if (request.CustomerCardId is not int cardId)
        {
            return null;
        }

        CustomerCard? card = await _customerCardRepository.GetForCustomerAsync(cardId, request.CustomerId, ct);

        if (card is null)
        {
            throw new CheckoutValidationException($"Customer card {cardId} does not exist for customer {request.CustomerId}.");
        }

        return card;
    }

    // Inserts a Pending transaction, retrying on invoice clashes; null if the key already exists.
    private async Task<Transaction?> InsertPendingTransactionAsync(
        CheckoutOrder order, string idempotencyKey, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxInvoiceNumberAttempts; attempt++)
        {
            var transaction = NewPendingTransaction(order, idempotencyKey);
            var result = await _transactionRepository.InsertAsync(transaction, ct);

            if (result == TransactionInsertResult.Inserted)
            {
                return transaction;
            }

            if (result == TransactionInsertResult.DuplicateIdempotencyKey)
            {
                return null;
            }

            _logger.LogWarning("Invoice number {InvoiceNo} is already taken (attempt {Attempt}); generating another",
                transaction.InvoiceNo, attempt);
        }

        // Practically impossible; treat as a bug.
        throw new InvalidOperationException(
            $"No unique invoice number after {MaxInvoiceNumberAttempts} attempts.");
    }

    // Builds a new Pending transaction.
    private Transaction NewPendingTransaction(CheckoutOrder order, string idempotencyKey) => new()
    {
        CustomerId = order.Customer.Id,
        ProductId = order.Product.Id,
        CustomerCardId = order.Card?.Id,
        InvoiceNo = _invoiceNumberGenerator.Generate(),
        IdempotencyKey = idempotencyKey,
        Amount = order.Product.Price,
        Currency = order.Product.Currency,
        Status = TransactionStatus.Pending,
        PaymentProvider = _paymentGateway.ProviderName,
        CreatedAt = _timeProvider.GetUtcNow().UtcDateTime,
    };

    // Gets a 2C2P payment session and returns the checkout response.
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

        if (!result.IsSuccess)
        {
            await _transactionRepository.MarkFailedIfPendingAsync(transaction.Id, result.RespCode, result.RespDesc, CancellationToken.None);

            return new CheckoutResponse(transaction.InvoiceNo, TransactionStatus.Failed, null);
        }

        if (result.PaymentToken is null)
        {
            await MarkGatewayErrorAsync(transaction.Id);

            throw new PaymentGatewayException("2C2P reported success without a payment token.");
        }

        if (order.Card is not null)
        {
            return await _savedCardPayment.PayAsync(transaction, result.PaymentToken, order.Card);
        }

        if (result.RedirectUrl is null)
        {
            await MarkGatewayErrorAsync(transaction.Id);

            throw new PaymentGatewayException("2C2P reported success without a webPaymentUrl.");
        }

        await _transactionRepository.SetPaymentSessionAsync(transaction.Id, result.PaymentToken, result.RedirectUrl, CancellationToken.None);

        return new CheckoutResponse(transaction.InvoiceNo, TransactionStatus.Pending, result.RedirectUrl);
    }

    // Picks the session mode from the product and card.
    private static PaymentSessionMode ChooseMode(Product product, CustomerCard? card)
    {
        if (card is not null)
        {
            return PaymentSessionMode.SavedCard;
        }

        return product.PaymentType switch
        {
            PaymentType.OneTime => PaymentSessionMode.AnyMethod,
            PaymentType.Recurring => PaymentSessionMode.CardWithSaveOption,
            _ => throw new InvalidOperationException("Unsupported payment type.")
        };
    }

    // Calls the gateway; marks the transaction failed if it errors.
    private async Task<PaymentSessionResult> CreatePaymentSessionAsync(long transactionId, PaymentSessionRequest request)
    {
        try
        {
            return await _paymentGateway.CreatePaymentSessionAsync(request, CancellationToken.None);
        }
        catch (PaymentGatewayException)
        {
            await MarkGatewayErrorAsync(transactionId);
            throw;
        }
    }

    // Marks the transaction failed with a gateway error.
    private Task MarkGatewayErrorAsync(long transactionId) =>
        _transactionRepository.MarkFailedIfPendingAsync(
            transactionId, GatewayErrorCode, GatewayErrorDescription, CancellationToken.None);
    #endregion
}
