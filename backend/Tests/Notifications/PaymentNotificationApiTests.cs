using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain.Entities;
using Domain.Enums;
using Infra.Payments.TwoC2P;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Tests.Checkout;

namespace Tests.Notifications;

// API tests for the 2C2P notification endpoint with real signature checks (needs Docker).
public class PaymentNotificationApiTests(CheckoutApiFixture fixture) : IClassFixture<CheckoutApiFixture>
{
    private const string NotificationPath = "/api/payments/2c2p/notification";
    private const int ParallelNotifications = 5;

    // Seed data (see CustomerConfiguration / ProductConfiguration).
    private const int SeededCustomerId = 2;
    private const int SeededRecurringProductId = 3;
    private const decimal RecurringPrice = 120.00m;

    // Parallel success notifications apply once.
    [Fact]
    public async Task SignedSuccess_SentInParallel_MarksSucceededAndSavesTheCardOnce()
    {
        await using var api = fixture.CreateApi(paymentGateway: null);
        using var client = api.CreateClient();
        var transaction = await SeedPendingTransactionAsync();
        var token = Guid.NewGuid().ToString("N");

        // Fill the saved-cards cache first, so the test also proves the notification clears it.
        await client.GetAsync($"/api/customers/{SeededCustomerId}/cards");

        var notification = SignedNotification(transaction.InvoiceNo, "0000", token);
        var responses = await Task.WhenAll(
            Enumerable.Range(0, ParallelNotifications).Select(_ => PostNotificationAsync(client, notification)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        var saved = await GetTransactionAsync(transaction.Id);
        Assert.Equal(TransactionStatus.Succeeded, saved.Status);
        Assert.Equal("411111XXXXXX1111", saved.MaskedCardNo);
        Assert.NotNull(saved.PaidAt);

        await using var db = fixture.CreateDbContext();
        var card = await db.CustomerCards.SingleAsync(c => c.CustomerToken == token);

        var cards = await client.GetFromJsonAsync<JsonElement>($"/api/customers/{SeededCustomerId}/cards");
        Assert.Contains(cards.EnumerateArray(), c => c.GetProperty("id").GetInt32() == card.Id);
    }

    // Signed decline marks failed.
    [Fact]
    public async Task SignedDecline_MarksFailedWithTheReasonAndSavesNoCard()
    {
        await using var api = fixture.CreateApi(paymentGateway: null);
        using var client = api.CreateClient();
        var transaction = await SeedPendingTransactionAsync();
        var token = Guid.NewGuid().ToString("N");

        using var response = await PostNotificationAsync(client, SignedNotification(transaction.InvoiceNo, "4005", token));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await GetTransactionAsync(transaction.Id);
        Assert.Equal(TransactionStatus.Failed, saved.Status);
        Assert.Equal("4005", saved.RespCode);

        await using var db = fixture.CreateDbContext();
        Assert.False(await db.CustomerCards.AnyAsync(c => c.CustomerToken == token));
    }

    // Forged signature returns 400.
    [Fact]
    public async Task ForgedSignature_Returns400AndChangesNothing()
    {
        await using var api = fixture.CreateApi(paymentGateway: null);
        using var client = api.CreateClient();
        var transaction = await SeedPendingTransactionAsync();
        var attackerJwt = new TwoC2PJwt(Options.Create(new TwoC2POptions { SecretKey = "attacker-secret-key-that-is-long-enough" }));
        var forged = attackerJwt.Sign(NotificationPayload(transaction.InvoiceNo, "0000", customerToken: null));

        using var response = await PostNotificationAsync(client, forged);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Invalid notification", problem.GetProperty("title").GetString());
        Assert.Equal(TransactionStatus.Pending, (await GetTransactionAsync(transaction.Id)).Status);
    }

    // Unknown invoice returns 200.
    [Fact]
    public async Task UnknownInvoice_Returns200SoTheProviderStopsRetrying()
    {
        await using var api = fixture.CreateApi(paymentGateway: null);
        using var client = api.CreateClient();

        using var response = await PostNotificationAsync(client, SignedNotification("INV-NOT-OURS", "0000", customerToken: null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // Builds a signed notification payload.
    private string SignedNotification(string invoiceNo, string respCode, string? customerToken) =>
        fixture.SignAs2C2P(NotificationPayload(invoiceNo, respCode, customerToken));

    // Notification payload using 2C2P field names.
    private static object NotificationPayload(string invoiceNo, string respCode, string? customerToken) => new
    {
        merchantID = "TEST_MERCHANT",
        invoiceNo,
        amount = RecurringPrice,
        currencyCode = "SGD",
        channelCode = "CC",
        accountNo = "411111XXXXXX1111",
        tranRef = "tran-ref-1",
        customerToken,
        respCode,
        respDesc = respCode == "0000" ? "Transaction is successful." : "Insufficient funds",
    };

    // Posts a notification.
    private static Task<HttpResponseMessage> PostNotificationAsync(HttpClient client, string payload) =>
        client.PostAsJsonAsync(NotificationPath, new { payload });

    // Inserts a Pending transaction (call after the API host starts).
    private async Task<Transaction> SeedPendingTransactionAsync()
    {
        var unique = Guid.NewGuid().ToString("N");
        var transaction = new Transaction
        {
            CustomerId = SeededCustomerId,
            ProductId = SeededRecurringProductId,
            InvoiceNo = $"INV{unique[..20]}",
            IdempotencyKey = unique,
            Amount = RecurringPrice,
            Currency = "SGD",
            Status = TransactionStatus.Pending,
            PaymentProvider = TwoC2PPaymentGateway.Name,
            CreatedAt = DateTime.UtcNow,
        };

        await using var db = fixture.CreateDbContext();
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync();
        return transaction;
    }

    // Loads a transaction by id.
    private async Task<Transaction> GetTransactionAsync(long id)
    {
        await using var db = fixture.CreateDbContext();
        return await db.Transactions.AsNoTracking().SingleAsync(t => t.Id == id);
    }
}
