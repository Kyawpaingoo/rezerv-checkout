using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Application.Payments;
using Application.Transactions;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Tests.Checkout;

namespace Tests.Transactions;

// API tests for the transaction endpoints (needs Docker).
public class TransactionApiTests(CheckoutApiFixture fixture) : IClassFixture<CheckoutApiFixture>
{
    private const int SeededCustomerId = 1;
    private const int SeededRecurringProductId = 3;
    private const string SeededRecurringProductName = "Monthly Membership";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    // Known invoice returns details with no-store.
    [Fact]
    public async Task KnownInvoice_ReturnsTheDetailsAndForbidsCaching()
    {
        await using var api = fixture.CreateApi(paymentGateway: null);
        using var client = api.CreateClient();
        var transaction = await SeedTransactionAsync(TransactionStatus.Pending);

        using var response = await client.GetAsync($"/api/transactions/{transaction.InvoiceNo}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);

        var body = (await response.Content.ReadFromJsonAsync<TransactionResponse>(JsonOptions))!;
        Assert.Equal(transaction.InvoiceNo, body.InvoiceNo);
        Assert.Equal(TransactionStatus.Pending, body.Status);
        Assert.Equal(SeededCustomerId, body.CustomerId);
        Assert.Equal(SeededRecurringProductId, body.ProductId);
        Assert.Equal(SeededRecurringProductName, body.ProductName);
        Assert.Equal(120.00m, body.Amount);
        Assert.Null(body.FailureReason);
    }

    // Status changes show on the next read.
    [Fact]
    public async Task StatusChange_IsVisibleOnTheNextRead()
    {
        await using var api = fixture.CreateApi(paymentGateway: null);
        using var client = api.CreateClient();
        var transaction = await SeedTransactionAsync(TransactionStatus.Pending);
        await client.GetAsync($"/api/transactions/{transaction.InvoiceNo}");

        // What the notification does, done directly: the next read must not return a stale Pending.
        await using (var db = fixture.CreateDbContext())
        {
            await db.Transactions
                .Where(t => t.Id == transaction.Id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.Status, TransactionStatus.Failed)
                    .SetProperty(t => t.RespDesc, "Insufficient funds"));
        }

        var body = await client.GetFromJsonAsync<TransactionResponse>($"/api/transactions/{transaction.InvoiceNo}", JsonOptions);

        Assert.Equal(TransactionStatus.Failed, body!.Status);
        Assert.Equal("Insufficient funds", body.FailureReason);
    }

    // Paid transaction shows the payment method name.
    [Fact]
    public async Task PaidTransaction_NamesThePaymentMethodWithoutStoringIt()
    {
        // The real 2C2P gateway, so its channel code table is used.
        await using var api = fixture.CreateApi(paymentGateway: null);
        using var client = api.CreateClient();
        var transaction = await SeedTransactionAsync(TransactionStatus.Succeeded);
        await using (var db = fixture.CreateDbContext())
        {
            await db.Transactions
                .Where(t => t.Id == transaction.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.PaymentChannel, "MA"));
        }

        var body = await client.GetFromJsonAsync<TransactionResponse>($"/api/transactions/{transaction.InvoiceNo}", JsonOptions);

        Assert.Equal("MA", body!.PaymentChannel);
        Assert.Equal("Mastercard", body.PaymentMethod);
    }

    // Unknown invoice returns 404.
    [Fact]
    public async Task UnknownInvoice_Returns404()
    {
        await using var api = fixture.CreateApi(paymentGateway: null);
        using var client = api.CreateClient();

        using var response = await client.GetAsync("/api/transactions/INV-DOES-NOT-EXIST");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // Inquiry records a saved-card result.
    [Fact]
    public async Task Inquiry_PendingSavedCardPayment_RecordsTheConfirmedResult()
    {
        var paymentGateway = new FakePaymentGateway
        {
            InquiryResultFor = invoiceNo => new PaymentResult(
                invoiceNo, 120.00m, "SGD", PaymentOutcome.Succeeded, "0000", "Transaction is successful.",
                PaymentChannel: "CC", MaskedCardNo: "411111XXXXXX1111", ProviderRef: "tran-ref-1", CustomerToken: null),
        };
        await using var api = fixture.CreateApi(paymentGateway);
        using var client = api.CreateClient();
        var transaction = await SeedTransactionAsync(TransactionStatus.Pending, withSavedCard: true);

        using var response = await client.PostAsync($"/api/transactions/{transaction.InvoiceNo}/inquiry", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<TransactionResponse>(JsonOptions))!;
        Assert.Equal(TransactionStatus.Succeeded, body.Status);
        Assert.Equal("411111XXXXXX1111", body.MaskedCardNo);
        Assert.Equal(1, paymentGateway.InquiryCallCount);
    }

    // Inquiry marks a hosted-page payment succeeded.
    [Fact]
    public async Task Inquiry_HostedPagePaymentConfirmedByInquiry_MarksSucceeded()
    {
        // The fallback for a lost backend notification.
        var paymentGateway = new FakePaymentGateway
        {
            InquiryResultFor = invoiceNo => SuccessResult(invoiceNo, customerToken: null),
        };
        await using var api = fixture.CreateApi(paymentGateway);
        using var client = api.CreateClient();
        var transaction = await SeedTransactionAsync(TransactionStatus.Pending);

        using var response = await client.PostAsync($"/api/transactions/{transaction.InvoiceNo}/inquiry", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<TransactionResponse>(JsonOptions))!;
        Assert.Equal(TransactionStatus.Succeeded, body.Status);
        Assert.Equal("411111XXXXXX1111", body.MaskedCardNo);
        Assert.Equal(1, paymentGateway.InquiryCallCount);
    }

    // Cancelled hosted-page payment is marked failed.
    [Fact]
    public async Task Inquiry_HostedPagePaymentCancelled_MarksFailedWithTheReason()
    {
        // 2C2P sends no backend notification when the customer cancels on the hosted page: Inquiry settles it.
        var paymentGateway = new FakePaymentGateway
        {
            InquiryResultFor = invoiceNo => UnpaidResult(invoiceNo, PaymentOutcome.Failed, "0003", "Transaction is cancelled."),
        };
        await using var api = fixture.CreateApi(paymentGateway);
        using var client = api.CreateClient();
        var transaction = await SeedTransactionAsync(TransactionStatus.Pending);

        using var response = await client.PostAsync($"/api/transactions/{transaction.InvoiceNo}/inquiry", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<TransactionResponse>(JsonOptions))!;
        Assert.Equal(TransactionStatus.Failed, body.Status);
        Assert.Equal("Transaction is cancelled.", body.FailureReason);

        // What the result page's "Go back" needs to preselect the same purchase.
        Assert.Equal(SeededCustomerId, body.CustomerId);
        Assert.Equal(SeededRecurringProductId, body.ProductId);
    }

    // Not-started payment stays Pending.
    [Fact]
    public async Task Inquiry_HostedPagePaymentNotStartedYet_StaysPending()
    {
        // The customer is still on the hosted page: 2C2P has no payment yet, which must not fail the row.
        var paymentGateway = new FakePaymentGateway
        {
            InquiryResultFor = invoiceNo => UnpaidResult(invoiceNo, PaymentOutcome.Pending, "2002", "Transaction not found."),
        };
        await using var api = fixture.CreateApi(paymentGateway);
        using var client = api.CreateClient();
        var transaction = await SeedTransactionAsync(TransactionStatus.Pending);

        using var response = await client.PostAsync($"/api/transactions/{transaction.InvoiceNo}/inquiry", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<TransactionResponse>(JsonOptions))!;
        Assert.Equal(TransactionStatus.Pending, body.Status);
        Assert.Equal(1, paymentGateway.InquiryCallCount);
    }

    // No payment token skips the gateway.
    [Fact]
    public async Task Inquiry_HostedPageWithoutPaymentToken_DoesNotCallTheGateway()
    {
        // Checkout never got a payment page back, so the customer can't have paid.
        var paymentGateway = new FakePaymentGateway
        {
            InquiryResultFor = invoiceNo => SuccessResult(invoiceNo, customerToken: null),
        };
        await using var api = fixture.CreateApi(paymentGateway);
        using var client = api.CreateClient();
        var transaction = await SeedTransactionAsync(TransactionStatus.Pending, paymentToken: null);

        using var response = await client.PostAsync($"/api/transactions/{transaction.InvoiceNo}/inquiry", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<TransactionResponse>(JsonOptions))!;
        Assert.Equal(TransactionStatus.Pending, body.Status);
        Assert.Equal(0, paymentGateway.InquiryCallCount);
    }

    // Recurring success saves the card once.
    [Fact]
    public async Task Inquiry_RecurringHostedPageSuccessWithToken_SavesTheCardOnce()
    {
        var customerToken = $"token-{Guid.NewGuid():N}";
        var paymentGateway = new FakePaymentGateway
        {
            InquiryResultFor = invoiceNo => SuccessResult(invoiceNo, customerToken),
        };
        await using var api = fixture.CreateApi(paymentGateway);
        using var client = api.CreateClient();
        var transaction = await SeedTransactionAsync(TransactionStatus.Pending);

        // Asked twice (e.g. return + "Check again"): the second answer finds the row already final.
        await client.PostAsync($"/api/transactions/{transaction.InvoiceNo}/inquiry", content: null);
        await client.PostAsync($"/api/transactions/{transaction.InvoiceNo}/inquiry", content: null);

        await using var db = fixture.CreateDbContext();
        var cards = await db.CustomerCards.Where(c => c.CustomerToken == customerToken).ToListAsync();
        var card = Assert.Single(cards);
        var stored = await db.Transactions.SingleAsync(t => t.Id == transaction.Id);
        Assert.Equal(TransactionStatus.Succeeded, stored.Status);
        Assert.Equal(card.Id, stored.CustomerCardId);
        Assert.Equal(1, paymentGateway.InquiryCallCount);
    }

    // Inquiry for unknown invoice returns 404.
    [Fact]
    public async Task Inquiry_UnknownInvoice_Returns404()
    {
        await using var api = fixture.CreateApi(new FakePaymentGateway());
        using var client = api.CreateClient();

        using var response = await client.PostAsync("/api/transactions/INV-DOES-NOT-EXIST/inquiry", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // Inserts a transaction (call after the API host starts).
    private async Task<Transaction> SeedTransactionAsync(
        TransactionStatus status, bool withSavedCard = false, string? paymentToken = FakePaymentGateway.PaymentToken)
    {
        var unique = Guid.NewGuid().ToString("N");
        var transaction = new Transaction
        {
            CustomerId = SeededCustomerId,
            ProductId = SeededRecurringProductId,
            InvoiceNo = $"INV{unique[..20]}",
            IdempotencyKey = unique,
            Amount = 120.00m,
            Currency = "SGD",
            Status = status,
            PaymentProvider = "2C2P",
            PaymentToken = paymentToken,
            CreatedAt = DateTime.UtcNow,
        };

        await using var db = fixture.CreateDbContext();
        if (withSavedCard)
        {
            transaction.CustomerCard = new CustomerCard
            {
                CustomerId = SeededCustomerId,
                CustomerToken = $"token-{unique}",
                MaskedCardNo = "411111XXXXXX1111",
                CreatedAt = DateTime.UtcNow,
            };
        }

        db.Transactions.Add(transaction);
        await db.SaveChangesAsync();
        return transaction;
    }

    // Builds a successful payment result.
    private static PaymentResult SuccessResult(string invoiceNo, string? customerToken) => new(
        invoiceNo, 120.00m, "SGD", PaymentOutcome.Succeeded, "0000", "Transaction is successful.",
        PaymentChannel: "VI", MaskedCardNo: "411111XXXXXX1111", ProviderRef: "tran-ref-1", CustomerToken: customerToken);

    // Builds a non-success payment result.
    private static PaymentResult UnpaidResult(string invoiceNo, PaymentOutcome outcome, string respCode, string respDesc) => new(
        invoiceNo, 120.00m, "SGD", outcome, respCode, respDesc,
        PaymentChannel: null, MaskedCardNo: null, ProviderRef: null, CustomerToken: null);
}
