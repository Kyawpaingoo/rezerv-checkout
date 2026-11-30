using Application;
using Application.Notifications;
using Application.PaymentResults;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Tests.Checkout;

namespace Tests.Notifications;

// PaymentNotificationService against in-memory fakes: no Docker needed.
public class PaymentNotificationServiceTests
{
    private const int CustomerId = 1;
    private const string InvoiceNo = "INV20261129080000123456";
    private const decimal Amount = 120.00m;
    private const string Currency = "SGD";
    private const string Payload = "signed-jwt";
    private const string CustomerToken = "20052010380915759367";
    private const string MaskedCardNo = "411111XXXXXX1111";

    private static readonly DateTimeOffset Now = new(2026, 11, 29, 8, 0, 0, TimeSpan.Zero);

    private readonly InMemoryTransactionRepository transactions = new();
    private readonly InMemoryCustomerCardRepository cards = new();
    private readonly FakeCacheService cache = new();
    private readonly FakePaymentGateway paymentGateway = new();
    private readonly PaymentNotificationService service;

    public PaymentNotificationServiceTests()
    {
        var recorder = new PaymentResultRecorder(
            transactions, cards, cache, new FixedTimeProvider(Now), NullLogger<PaymentResultRecorder>.Instance);
        service = new PaymentNotificationService(
            paymentGateway, transactions, recorder, NullLogger<PaymentNotificationService>.Instance);
    }

    [Fact]
    public async Task Success_MarksSucceededWithTheProviderDetails()
    {
        var transaction = SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = SuccessResult(customerToken: null);

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Equal(TransactionStatus.Succeeded, transaction.Status);
        Assert.Equal("CC", transaction.PaymentChannel);
        Assert.Equal(MaskedCardNo, transaction.MaskedCardNo);
        Assert.Equal("tran-ref-1", transaction.ProviderRef);
        Assert.Equal("0000", transaction.RespCode);
        Assert.Equal(Now.UtcDateTime, transaction.PaidAt);
        Assert.Empty(cards.All);
    }

    [Fact]
    public async Task Success_WithACustomerToken_SavesTheCardAndClearsTheCardsCache()
    {
        SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = SuccessResult(CustomerToken);

        await service.HandleAsync(Payload, CancellationToken.None);

        var card = Assert.Single(cards.All);
        Assert.Equal(CustomerId, card.CustomerId);
        Assert.Equal(CustomerToken, card.CustomerToken);
        Assert.Equal(MaskedCardNo, card.MaskedCardNo);
        Assert.Equal(LookupCache.CustomerCardsKey(CustomerId), Assert.Single(cache.RemovedKeys));
    }

    [Fact]
    public async Task Success_WithACustomerToken_LinksTheTransactionToTheNewCard()
    {
        var transaction = SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = SuccessResult(CustomerToken);

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Equal(Assert.Single(cards.All).Id, transaction.CustomerCardId);
    }

    [Fact]
    public async Task Success_WithoutACustomerToken_LinksNoCard()
    {
        var transaction = SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = SuccessResult(customerToken: null);

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Null(transaction.CustomerCardId);
    }

    [Fact]
    public async Task Success_WithATokenTheCustomerAlreadySaved_LinksTheExistingCard()
    {
        // The same card saved by an earlier payment, or an earlier copy that crashed before linking.
        await cards.InsertAsync(new CustomerCard
        {
            CustomerId = CustomerId, CustomerToken = CustomerToken, MaskedCardNo = MaskedCardNo, CreatedAt = Now.UtcDateTime,
        }, CancellationToken.None);
        var existingCard = Assert.Single(cards.All);
        var transaction = SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = SuccessResult(CustomerToken);

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Single(cards.All);
        Assert.Equal(existingCard.Id, transaction.CustomerCardId);
        Assert.Empty(cache.RemovedKeys);
    }

    [Fact]
    public async Task Success_ForASavedCardPayment_KeepsTheCardItWasChargedWith()
    {
        const int chargedCardId = 42;
        var transaction = SeedPendingTransaction();
        transaction.CustomerCardId = chargedCardId;
        paymentGateway.PaymentResultToRead = SuccessResult("another-token");

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Equal(chargedCardId, transaction.CustomerCardId);
        Assert.Empty(cards.All);
        Assert.Empty(cache.RemovedKeys);
    }

    [Fact]
    public async Task Success_ForASavedCardPayment_WithTheSameToken_SavesNoCard()
    {
        await cards.InsertAsync(new CustomerCard
        {
            CustomerId = CustomerId, CustomerToken = CustomerToken, MaskedCardNo = MaskedCardNo, CreatedAt = Now.UtcDateTime,
        }, CancellationToken.None);
        var chargedCard = Assert.Single(cards.All);
        var transaction = SeedPendingTransaction();
        transaction.CustomerCardId = chargedCard.Id;
        paymentGateway.PaymentResultToRead = SuccessResult(CustomerToken);

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Equal(TransactionStatus.Succeeded, transaction.Status);
        Assert.Single(cards.All);
        Assert.Equal(chargedCard.Id, transaction.CustomerCardId);
        Assert.Empty(cache.RemovedKeys);
    }

    [Fact]
    public async Task Success_WithAnEmptyCustomerToken_SavesNoCard()
    {
        SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = SuccessResult(customerToken: "");

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Empty(cards.All);
        Assert.Empty(cache.RemovedKeys);
    }

    [Fact]
    public async Task DuplicateSuccess_SavesTheCardOnceAndKeepsTheFirstPaidAt()
    {
        var transaction = SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = SuccessResult(CustomerToken);
        await service.HandleAsync(Payload, CancellationToken.None);
        var firstPaidAt = transaction.PaidAt;

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Equal(TransactionStatus.Succeeded, transaction.Status);
        Assert.Equal(firstPaidAt, transaction.PaidAt);
        Assert.Single(cards.All);
        Assert.Single(cache.RemovedKeys);
    }

    [Fact]
    public async Task DuplicateSuccess_AfterACrashBeforeTheCardWasSaved_SavesTheCard()
    {
        // The first copy marked the row Succeeded and then failed before inserting the card.
        var transaction = SeedPendingTransaction();
        transaction.Status = TransactionStatus.Succeeded;
        paymentGateway.PaymentResultToRead = SuccessResult(CustomerToken);

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Single(cards.All);
    }

    [Fact]
    public async Task Decline_MarksFailedWithTheProviderReasonAndSavesNoCard()
    {
        var transaction = SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = SuccessResult(CustomerToken) with
        {
            Outcome = PaymentOutcome.Failed,
            RespCode = "4005",
            RespDesc = "Insufficient funds",
        };

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Equal(TransactionStatus.Failed, transaction.Status);
        Assert.Equal("4005", transaction.RespCode);
        Assert.Equal("Insufficient funds", transaction.RespDesc);
        Assert.Null(transaction.PaidAt);
        Assert.Empty(cards.All);
    }

    [Fact]
    public async Task PendingResult_LeavesThePaymentPendingSoALaterSuccessCanStillApply()
    {
        var transaction = SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = SuccessResult(CustomerToken) with
        {
            Outcome = PaymentOutcome.Pending,
            RespCode = "0001",
            RespDesc = "Transaction is pending",
        };

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Equal(TransactionStatus.Pending, transaction.Status);
        Assert.Null(transaction.RespCode);
        Assert.Empty(cards.All);

        paymentGateway.PaymentResultToRead = SuccessResult(customerToken: null);
        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Equal(TransactionStatus.Succeeded, transaction.Status);
    }

    [Theory]
    [InlineData("1.00", Currency)]
    [InlineData("120.00", "THB")]
    public async Task AmountOrCurrencyMismatch_MarksFailedAndNeverSucceeded(string reportedAmount, string reportedCurrency)
    {
        var transaction = SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = SuccessResult(CustomerToken) with
        {
            Amount = decimal.Parse(reportedAmount, System.Globalization.CultureInfo.InvariantCulture),
            Currency = reportedCurrency,
        };

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Equal(TransactionStatus.Failed, transaction.Status);
        Assert.Equal("MISMATCH", transaction.RespCode);
        Assert.Empty(cards.All);
    }

    [Fact]
    public async Task AmountWithMoreDecimalPlaces_StillMatches()
    {
        var transaction = SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = SuccessResult(customerToken: null) with { Amount = 120.00000m };

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Equal(TransactionStatus.Succeeded, transaction.Status);
    }

    [Fact]
    public async Task SuccessForAFailedTransaction_LeavesItFailedAndSavesNoCard()
    {
        var transaction = SeedPendingTransaction();
        transaction.Status = TransactionStatus.Failed;
        transaction.RespCode = "4005";
        paymentGateway.PaymentResultToRead = SuccessResult(CustomerToken);

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Equal(TransactionStatus.Failed, transaction.Status);
        Assert.Equal("4005", transaction.RespCode);
        Assert.Empty(cards.All);
    }

    [Fact]
    public async Task UnknownInvoice_ChangesNothing()
    {
        var transaction = SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = SuccessResult(CustomerToken) with { InvoiceNo = "INV-NOT-OURS" };

        await service.HandleAsync(Payload, CancellationToken.None);

        Assert.Equal(TransactionStatus.Pending, transaction.Status);
        Assert.Empty(cards.All);
    }

    [Fact]
    public async Task InvalidSignature_ThrowsAndChangesNothing()
    {
        var transaction = SeedPendingTransaction();
        paymentGateway.PaymentResultToRead = null;

        await Assert.ThrowsAsync<PaymentNotificationException>(
            () => service.HandleAsync(Payload, CancellationToken.None));

        Assert.Equal(TransactionStatus.Pending, transaction.Status);
    }

    private Transaction SeedPendingTransaction()
    {
        var transaction = new Transaction
        {
            CustomerId = CustomerId,
            ProductId = 3,
            InvoiceNo = InvoiceNo,
            IdempotencyKey = Guid.NewGuid().ToString(),
            Amount = Amount,
            Currency = Currency,
            Status = TransactionStatus.Pending,
            PaymentProvider = FakePaymentGateway.Name,
            CreatedAt = Now.UtcDateTime,
        };
        transactions.Seed(transaction);
        return transaction;
    }

    private static PaymentResult SuccessResult(string? customerToken) => new(
        InvoiceNo, Amount, Currency, PaymentOutcome.Succeeded, "0000", "Transaction is successful.",
        PaymentChannel: "CC", MaskedCardNo, ProviderRef: "tran-ref-1", customerToken);
}
