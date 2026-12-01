using Application.Checkout;
using Application.PaymentResults;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tests.Checkout;

// Unit tests for CheckoutService using in-memory fakes.
public class CheckoutServiceTests
{
    private const int CustomerId = 1;
    private const int OtherCustomerId = 2;
    private const int UnknownId = 99;
    private const int OneTimeProductId = 1;
    private const int RecurringProductId = 3;
    private const int SavedCardId = 10;
    private const int OtherCustomersCardId = 20;
    private const string SavedCardToken = "saved-card-token";
    private const string SavedCardMaskedNo = "411111XXXXXX1111";
    private const string Currency = "SGD";
    private const decimal OneTimePrice = 25.00m;

    private readonly InMemoryTransactionRepository transactions = new();
    private readonly FakeDistributedLock distributedLock = new();
    private readonly FakePaymentGateway paymentGateway = new();
    private readonly CheckoutService service;

    public CheckoutServiceTests()
    {
        var customers = new InMemoryCustomerRepository(
            new Customer { Id = CustomerId, FirstName = "Aisha", LastName = "Tan", Email = "aisha@example.test" },
            new Customer { Id = OtherCustomerId, FirstName = "Wei Jie", LastName = "Lim", Email = "weijie@example.test" });

        var products = new InMemoryProductRepository(
            new Product
            {
                Id = OneTimeProductId, Name = "Drop-in Class", Description = "One class.",
                Price = OneTimePrice, Currency = Currency, PaymentType = PaymentType.OneTime,
            },
            new Product
            {
                Id = RecurringProductId, Name = "Monthly Membership", Description = "Unlimited classes.",
                Price = 120.00m, Currency = Currency, PaymentType = PaymentType.Recurring,
            });

        var cards = new InMemoryCustomerCardRepository(
            new CustomerCard
            {
                Id = SavedCardId, CustomerId = CustomerId, CustomerToken = SavedCardToken,
                MaskedCardNo = SavedCardMaskedNo, CreatedAt = DateTime.UtcNow,
            },
            new CustomerCard
            {
                Id = OtherCustomersCardId, CustomerId = OtherCustomerId, CustomerToken = "other-token",
                MaskedCardNo = "520000XXXXXX0007", CreatedAt = DateTime.UtcNow,
            });

        // Real saved-card services over the fakes.
        var recorder = new PaymentResultRecorder(
            transactions, cards, new FakeCacheService(), TimeProvider.System, NullLogger<PaymentResultRecorder>.Instance);
        var inquiry = new PaymentInquiryService(paymentGateway, recorder, NullLogger<PaymentInquiryService>.Instance);
        var savedCardPayment = new SavedCardPayment(
            paymentGateway, transactions, inquiry, NullLogger<SavedCardPayment>.Instance);

        service = new CheckoutService(
            customers, products, cards, transactions, distributedLock, paymentGateway, savedCardPayment,
            new InvoiceNumberGenerator(TimeProvider.System), TimeProvider.System,
            NullLogger<CheckoutService>.Instance);
    }

    // One-time product returns the hosted page URL.
    [Fact]
    public async Task CheckoutAsync_OneTimeProduct_SavesPendingTransactionAndReturnsHostedPageUrl()
    {
        var response = await CheckoutAsync(OneTimeProductId);

        Assert.Equal(TransactionStatus.Pending, response.Status);
        Assert.Equal(FakePaymentGateway.RedirectUrlFor(response.InvoiceNo), response.RedirectUrl);

        var saved = Assert.Single(transactions.All);
        Assert.Equal(response.InvoiceNo, saved.InvoiceNo);
        Assert.Equal(TransactionStatus.Pending, saved.Status);
        Assert.Equal(OneTimePrice, saved.Amount);
        Assert.Equal(Currency, saved.Currency);
        Assert.Equal(FakePaymentGateway.Name, saved.PaymentProvider);
        Assert.Equal(FakePaymentGateway.PaymentToken, saved.PaymentToken);
        Assert.Equal(response.RedirectUrl, saved.RedirectUrl);

        var sent = paymentGateway.LastRequest!;
        Assert.Equal(PaymentSessionMode.AnyMethod, sent.Mode);
        Assert.Equal(OneTimePrice, sent.Amount);
        Assert.Equal(response.InvoiceNo, sent.InvoiceNo);
    }

    // Recurring product asks for card with save option.
    [Fact]
    public async Task CheckoutAsync_RecurringProduct_AsksForCardWithSaveOption()
    {
        await CheckoutAsync(RecurringProductId);

        Assert.Equal(PaymentSessionMode.CardWithSaveOption, paymentGateway.LastRequest!.Mode);
    }

    // Saved card sends its token and links the card.
    [Fact]
    public async Task CheckoutAsync_SavedCard_SendsTheCustomerTokenAndLinksTheCard()
    {
        await CheckoutAsync(RecurringProductId, SavedCardId);

        Assert.Equal(PaymentSessionMode.SavedCard, paymentGateway.LastRequest!.Mode);
        Assert.Equal(SavedCardToken, paymentGateway.LastRequest.SavedCardToken);
        Assert.Equal(SavedCardId, Assert.Single(transactions.All).CustomerCardId);
    }

    // Same key replays the original response.
    [Fact]
    public async Task CheckoutAsync_SameKeyTwice_ReturnsOriginalResponseWithoutCallingTheGatewayAgain()
    {
        var key = NewKey();

        var first = await CheckoutAsync(OneTimeProductId, idempotencyKey: key);
        var second = await CheckoutAsync(OneTimeProductId, idempotencyKey: key);

        Assert.Equal(first, second);
        Assert.Equal(1, paymentGateway.CallCount);
        Assert.Single(transactions.All);
    }

    // Invalid references throw and create nothing.
    [Theory]
    [InlineData(UnknownId, OneTimeProductId, null)]
    [InlineData(CustomerId, UnknownId, null)]
    [InlineData(CustomerId, OneTimeProductId, UnknownId)]
    [InlineData(CustomerId, OneTimeProductId, OtherCustomersCardId)]
    public async Task CheckoutAsync_InvalidReference_ThrowsValidationAndCreatesNothing(
        int customerId, int productId, int? cardId)
    {
        var request = new CheckoutRequest(customerId, productId, cardId);

        await Assert.ThrowsAsync<CheckoutValidationException>(
            () => service.CheckoutAsync(request, NewKey(), CancellationToken.None));

        Assert.Empty(transactions.All);
        Assert.Equal(0, paymentGateway.CallCount);
    }

    // Non-UUID key is rejected.
    [Fact]
    public async Task CheckoutAsync_KeyIsNotAUuid_ThrowsValidationException()
    {
        var request = new CheckoutRequest(CustomerId, OneTimeProductId, null);

        // Maps to HTTP 400.
        await Assert.ThrowsAsync<CheckoutValidationException>(
            () => service.CheckoutAsync(request, "not-a-uuid", CancellationToken.None));
    }

    // Lock key is based on the idempotency key.
    [Fact]
    public async Task CheckoutAsync_LocksOnTheIdempotencyKey()
    {
        var key = NewKey();

        await CheckoutAsync(OneTimeProductId, idempotencyKey: key);

        // One lock per purchase attempt.
        Assert.Contains(key, Assert.Single(distributedLock.AcquiredKeys));
    }

    // Held lock throws in-progress.
    [Fact]
    public async Task CheckoutAsync_LockHeldByAnotherRequest_ThrowsInProgressWithoutCallingTheGateway()
    {
        distributedLock.IsHeldByAnotherRequest = true;

        await Assert.ThrowsAsync<CheckoutInProgressException>(() => CheckoutAsync(OneTimeProductId));

        Assert.Empty(transactions.All);
        Assert.Equal(0, paymentGateway.CallCount);
    }

    // Unfinished first request throws in-progress.
    [Fact]
    public async Task CheckoutAsync_FirstRequestStillWaitingOnTheGateway_ThrowsInProgress()
    {
        var key = NewKey();
        transactions.Seed(ExistingTransaction(key, TransactionStatus.Pending, redirectUrl: null));

        await Assert.ThrowsAsync<CheckoutInProgressException>(
            () => CheckoutAsync(OneTimeProductId, idempotencyKey: key));

        Assert.Equal(0, paymentGateway.CallCount);
    }

    // Failed transaction is replayed.
    [Fact]
    public async Task CheckoutAsync_KeyOfAFailedTransaction_ReplaysTheFailureWithoutCallingTheGateway()
    {
        var key = NewKey();
        var failed = ExistingTransaction(key, TransactionStatus.Failed, redirectUrl: null);
        transactions.Seed(failed);

        var response = await CheckoutAsync(OneTimeProductId, idempotencyKey: key);

        Assert.Equal(new CheckoutResponse(failed.InvoiceNo, TransactionStatus.Failed, null), response);
        Assert.Equal(0, paymentGateway.CallCount);
    }

    // Gateway decline marks the transaction failed.
    [Fact]
    public async Task CheckoutAsync_GatewayDeclines_MarksFailedWithTheProviderReason()
    {
        paymentGateway.ResultToReturn = new PaymentSessionResult(
            IsSuccess: false, PaymentToken: null, RedirectUrl: null, "9015", "Invalid currency");

        var response = await CheckoutAsync(OneTimeProductId);

        Assert.Equal(TransactionStatus.Failed, response.Status);
        Assert.Null(response.RedirectUrl);

        var saved = Assert.Single(transactions.All);
        Assert.Equal(TransactionStatus.Failed, saved.Status);
        Assert.Equal("9015", saved.RespCode);
        Assert.Equal("Invalid currency", saved.RespDesc);
    }

    // Unreachable gateway marks failed and rethrows.
    [Fact]
    public async Task CheckoutAsync_GatewayUnreachable_MarksFailedAndRethrows()
    {
        paymentGateway.ExceptionToThrow = new PaymentGatewayException("2C2P request timed out.");

        await Assert.ThrowsAsync<PaymentGatewayException>(() => CheckoutAsync(OneTimeProductId));

        // Failed, so a retry gets a final answer.
        Assert.Equal(TransactionStatus.Failed, Assert.Single(transactions.All).Status);
    }

    // Success without redirect URL marks failed.
    [Fact]
    public async Task CheckoutAsync_GatewaySuccessWithoutRedirectUrl_MarksFailedAndThrows()
    {
        paymentGateway.ResultToReturn = new PaymentSessionResult(
            IsSuccess: true, FakePaymentGateway.PaymentToken, RedirectUrl: null, "0000", "Success");

        await Assert.ThrowsAsync<PaymentGatewayException>(() => CheckoutAsync(OneTimeProductId));

        Assert.Equal(TransactionStatus.Failed, Assert.Single(transactions.All).Status);
    }

    // Invoice clash retries with a new number.
    [Fact]
    public async Task CheckoutAsync_InvoiceNoAlreadyTaken_RetriesWithANewNumber()
    {
        transactions.InvoiceNoCollisionsToSimulate = 2;

        var response = await CheckoutAsync(OneTimeProductId);

        Assert.Equal(TransactionStatus.Pending, response.Status);
        Assert.Equal(response.InvoiceNo, Assert.Single(transactions.All).InvoiceNo);
        Assert.DoesNotContain(response.InvoiceNo, transactions.RejectedInvoiceNos);
        Assert.Equal(1, paymentGateway.CallCount);
    }

    // Repeated invoice clashes throw.
    [Fact]
    public async Task CheckoutAsync_InvoiceNoTakenOnEveryAttempt_ThrowsWithoutCallingTheGateway()
    {
        transactions.InvoiceNoCollisionsToSimulate = 3;

        await Assert.ThrowsAsync<InvalidOperationException>(() => CheckoutAsync(OneTimeProductId));

        Assert.Empty(transactions.All);
        Assert.Equal(0, paymentGateway.CallCount);
    }

    // Saved card confirmed by Inquiry succeeds.
    [Fact]
    public async Task CheckoutAsync_SavedCardConfirmedByInquiry_ReturnsSucceededWithoutRedirect()
    {
        paymentGateway.InquiryResultFor = invoiceNo => InquiryResult(invoiceNo, PaymentOutcome.Succeeded, "0000");

        var response = await CheckoutAsync(OneTimeProductId, SavedCardId);

        Assert.Equal(TransactionStatus.Succeeded, response.Status);
        Assert.Null(response.RedirectUrl);

        var charged = paymentGateway.LastSavedCardRequest!;
        Assert.Equal(response.InvoiceNo, charged.InvoiceNo);
        Assert.Equal(FakePaymentGateway.PaymentToken, charged.PaymentToken);
        Assert.Equal(SavedCardToken, charged.SavedCardToken);

        var saved = Assert.Single(transactions.All);
        Assert.Equal(TransactionStatus.Succeeded, saved.Status);
        Assert.Equal("CC", saved.PaymentChannel);
        Assert.Equal(SavedCardMaskedNo, saved.MaskedCardNo);
        Assert.Equal(FakePaymentGateway.PaymentToken, saved.PaymentToken);
        Assert.NotNull(saved.PaidAt);
        Assert.Equal(1, paymentGateway.InquiryCallCount);
    }

    // Saved card declined by Inquiry fails.
    [Fact]
    public async Task CheckoutAsync_SavedCardDeclinedByInquiry_MarksFailedWithTheReason()
    {
        paymentGateway.InquiryResultFor = invoiceNo => InquiryResult(invoiceNo, PaymentOutcome.Failed, "4005", "Do not honor");

        var response = await CheckoutAsync(OneTimeProductId, SavedCardId);

        Assert.Equal(TransactionStatus.Failed, response.Status);
        var saved = Assert.Single(transactions.All);
        Assert.Equal("4005", saved.RespCode);
        Assert.Equal("Do not honor", saved.RespDesc);
    }

    // Saved card pending at Inquiry stays Pending.
    [Fact]
    public async Task CheckoutAsync_SavedCardStillPendingAtInquiry_StaysPending()
    {
        paymentGateway.InquiryResultFor = invoiceNo => InquiryResult(invoiceNo, PaymentOutcome.Pending, "0001");

        var response = await CheckoutAsync(OneTimeProductId, SavedCardId);

        Assert.Equal(new CheckoutResponse(response.InvoiceNo, TransactionStatus.Pending, null), response);
        Assert.Equal(TransactionStatus.Pending, Assert.Single(transactions.All).Status);
    }

    // Amount mismatch marks failed.
    [Fact]
    public async Task CheckoutAsync_SavedCardInquiryReportsAnotherAmount_MarksFailed()
    {
        paymentGateway.InquiryResultFor = invoiceNo =>
            InquiryResult(invoiceNo, PaymentOutcome.Succeeded, "0000") with { Amount = 1.00m };

        var response = await CheckoutAsync(OneTimeProductId, SavedCardId);

        Assert.Equal(TransactionStatus.Failed, response.Status);
        Assert.Equal("MISMATCH", Assert.Single(transactions.All).RespCode);
    }

    // 3-D Secure returns the bank URL.
    [Fact]
    public async Task CheckoutAsync_SavedCardNeeds3DSecure_ReturnsTheUrlAndWaitsForTheReturn()
    {
        const string threeDSecureUrl = "https://bank.test/3ds";
        paymentGateway.SavedCardResultToReturn = new SavedCardPaymentResult("1001", "Redirect to 3DS", threeDSecureUrl);

        var response = await CheckoutAsync(OneTimeProductId, SavedCardId);

        Assert.Equal(new CheckoutResponse(response.InvoiceNo, TransactionStatus.Pending, threeDSecureUrl), response);
        Assert.Equal(threeDSecureUrl, Assert.Single(transactions.All).RedirectUrl);
        Assert.Equal(0, paymentGateway.InquiryCallCount);
    }

    // Do Payment error falls back to Inquiry.
    [Fact]
    public async Task CheckoutAsync_SavedCardDoPaymentUnreachable_AsksInquiryInsteadOfFailing()
    {
        // The card may have been charged even though Do Payment didn't answer.
        paymentGateway.SavedCardExceptionToThrow = new PaymentGatewayException("2C2P request timed out.");
        paymentGateway.InquiryResultFor = invoiceNo => InquiryResult(invoiceNo, PaymentOutcome.Succeeded, "0000");

        var response = await CheckoutAsync(OneTimeProductId, SavedCardId);

        Assert.Equal(TransactionStatus.Succeeded, response.Status);
        Assert.Equal(1, paymentGateway.InquiryCallCount);
    }

    // Inquiry error stays Pending and replays.
    [Fact]
    public async Task CheckoutAsync_SavedCardInquiryUnavailable_ReturnsPendingAndReplaysItWithoutNewCalls()
    {
        paymentGateway.InquiryResultFor = null;
        var key = NewKey();

        var first = await CheckoutAsync(OneTimeProductId, SavedCardId, key);
        var second = await CheckoutAsync(OneTimeProductId, SavedCardId, key);

        Assert.Equal(new CheckoutResponse(first.InvoiceNo, TransactionStatus.Pending, null), first);
        Assert.Equal(first, second);
        Assert.Equal(1, paymentGateway.CallCount);
        Assert.Equal(1, paymentGateway.SavedCardCallCount);
        Assert.Equal(1, paymentGateway.InquiryCallCount);
    }

    // Builds a fake Inquiry result.
    private static PaymentResult InquiryResult(
        string invoiceNo, PaymentOutcome outcome, string respCode, string respDesc = "Transaction is successful.") => new(
        invoiceNo, OneTimePrice, Currency, outcome, respCode, respDesc,
        PaymentChannel: "CC", SavedCardMaskedNo, ProviderRef: "tran-ref-1", CustomerToken: SavedCardToken);

    // Runs a checkout for the test customer.
    private Task<CheckoutResponse> CheckoutAsync(int productId, int? cardId = null, string? idempotencyKey = null) =>
        service.CheckoutAsync(
            new CheckoutRequest(CustomerId, productId, cardId), idempotencyKey ?? NewKey(), CancellationToken.None);

    // Creates a new idempotency key.
    private static string NewKey() => Guid.NewGuid().ToString();

    private static Transaction ExistingTransaction(string idempotencyKey, TransactionStatus status, string? redirectUrl) => new()
    {
        CustomerId = CustomerId,
        ProductId = OneTimeProductId,
        InvoiceNo = $"INV-{Guid.NewGuid():N}",
        IdempotencyKey = idempotencyKey,
        Amount = OneTimePrice,
        Currency = Currency,
        Status = status,
        PaymentProvider = FakePaymentGateway.Name,
        RedirectUrl = redirectUrl,
        CreatedAt = DateTime.UtcNow,
    };
}
