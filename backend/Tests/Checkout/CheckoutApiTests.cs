using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Application.Checkout;
using Application.Payments;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Tests.Checkout;

// API tests for POST /api/checkout with real MySQL and Redis (needs Docker).
public class CheckoutApiTests(CheckoutApiFixture fixture) : IClassFixture<CheckoutApiFixture>
{
    private const string CheckoutPath = "/api/checkout";
    private const string IdempotencyKeyHeader = "Idempotency-Key";
    private const int ParallelRequests = 10;

    // Seed data (see CustomerConfiguration / ProductConfiguration).
    private const int SeededCustomerId = 1;
    private const int SeededOneTimeProductId = 1;
    private const decimal SeededOneTimeProductPrice = 25.00m;

    // Keeps the first request busy while duplicates arrive.
    private static readonly TimeSpan GatewayDelay = TimeSpan.FromMilliseconds(500);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    // Parallel duplicates create one transaction.
    [Fact]
    public async Task ParallelRequestsWithOneKey_CreateOneTransactionAndCallTheGatewayOnce()
    {
        var gateway = new FakePaymentGateway { Delay = GatewayDelay };
        await using var api = fixture.CreateApi(gateway);
        using var client = api.CreateClient();
        var key = NewKey();

        var responses = await SendInParallelAsync(client, key);

        await AssertExactlyOnePaymentAsync(gateway, key, responses);

        // After the first request has finished, the same key replays the original response.
        using var replay = await PostCheckoutAsync(client, key);
        var replayed = await ReadCheckoutAsync(replay);
        var original = await GetTransactionAsync(key);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(original.InvoiceNo, replayed.InvoiceNo);
        Assert.Equal(original.RedirectUrl, replayed.RedirectUrl);
        Assert.Equal(1, gateway.CallCount);
    }

    // Unique index still protects without the lock.
    [Fact]
    public async Task ParallelRequestsWithOneKey_WithoutTheRedisLock_UniqueIndexStillAllowsOnePayment()
    {
        // Grants every lock, like RedisDistributedLock does when Redis is down.
        var noLock = new FakeDistributedLock();
        var gateway = new FakePaymentGateway { Delay = GatewayDelay };
        await using var api = fixture.CreateApi(gateway, noLock);
        using var client = api.CreateClient();
        var key = NewKey();

        var responses = await SendInParallelAsync(client, key);

        await AssertExactlyOnePaymentAsync(gateway, key, responses);
    }

    // Missing key returns 400.
    [Fact]
    public async Task MissingIdempotencyKey_Returns400WithoutCallingTheGateway()
    {
        var gateway = new FakePaymentGateway();
        await using var api = fixture.CreateApi(gateway);
        using var client = api.CreateClient();

        using var response = await client.PostAsJsonAsync(CheckoutPath, NewCheckoutRequest());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, gateway.CallCount);
    }

    // Saved card is charged and confirmed.
    [Fact]
    public async Task SavedCard_IsChargedAndConfirmedByInquiry()
    {
        // Inquiry must see the stored payment token.
        var gateway = new FakePaymentGateway
        {
            InquiryResultFor = invoiceNo => new PaymentResult(
                invoiceNo, SeededOneTimeProductPrice, "SGD", PaymentOutcome.Succeeded, "0000", "Transaction is successful.",
                PaymentChannel: "VI", MaskedCardNo: "411111XXXXXX1111", ProviderRef: "tran-ref-1", CustomerToken: null),
        };
        await using var api = fixture.CreateApi(gateway);
        using var client = api.CreateClient();
        var cardId = await SeedCardAsync();
        var key = NewKey();

        using var response = await PostCheckoutAsync(client, key, new CheckoutRequest(SeededCustomerId, SeededOneTimeProductId, cardId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadCheckoutAsync(response);
        Assert.Equal(TransactionStatus.Succeeded, body.Status);
        Assert.Null(body.RedirectUrl);
        Assert.Equal(1, gateway.SavedCardCallCount);
        Assert.Equal(1, gateway.InquiryCallCount);

        var stored = await GetTransactionAsync(key);
        Assert.Equal(TransactionStatus.Succeeded, stored.Status);
        Assert.Equal(cardId, stored.CustomerCardId);
    }

    // Inserts a saved card and returns its id.
    private async Task<int> SeedCardAsync()
    {
        var card = new CustomerCard
        {
            CustomerId = SeededCustomerId,
            CustomerToken = $"token-{Guid.NewGuid():N}",
            MaskedCardNo = "411111XXXXXX1111",
            CreatedAt = DateTime.UtcNow,
        };

        await using var db = fixture.CreateDbContext();
        db.CustomerCards.Add(card);
        await db.SaveChangesAsync();
        return card.Id;
    }

    // Asserts only one payment was made.
    private async Task AssertExactlyOnePaymentAsync(
        FakePaymentGateway gateway, string key, IReadOnlyList<HttpResponseMessage> responses)
    {
        Assert.Equal(1, gateway.CallCount);

        await using var db = fixture.CreateDbContext();
        Assert.Equal(1, await db.Transactions.CountAsync(t => t.IdempotencyKey == key));

        // Each duplicate either waited for the original result (200) or was told to retry (409).
        Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));

        var successes = responses.Where(r => r.StatusCode == HttpStatusCode.OK).ToList();
        Assert.NotEmpty(successes);

        var original = await GetTransactionAsync(key);
        foreach (var success in successes)
        {
            var body = await ReadCheckoutAsync(success);
            Assert.Equal(original.InvoiceNo, body.InvoiceNo);
            Assert.Equal(TransactionStatus.Pending, body.Status);
            Assert.Equal(FakePaymentGateway.RedirectUrlFor(original.InvoiceNo), body.RedirectUrl);
        }
    }

    // Sends the same checkout in parallel.
    private static async Task<IReadOnlyList<HttpResponseMessage>> SendInParallelAsync(HttpClient client, string key)
    {
        var requests = Enumerable.Range(0, ParallelRequests).Select(_ => PostCheckoutAsync(client, key));
        return await Task.WhenAll(requests);
    }

    // Posts a checkout request.
    private static Task<HttpResponseMessage> PostCheckoutAsync(
        HttpClient client, string key, CheckoutRequest? checkoutRequest = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, CheckoutPath)
        {
            Content = JsonContent.Create(checkoutRequest ?? NewCheckoutRequest()),
        };
        request.Headers.Add(IdempotencyKeyHeader, key);
        return client.SendAsync(request);
    }

    // Loads the transaction for a key.
    private async Task<Transaction> GetTransactionAsync(string key)
    {
        await using var db = fixture.CreateDbContext();
        return await db.Transactions.AsNoTracking().SingleAsync(t => t.IdempotencyKey == key);
    }

    // Reads the checkout response body.
    private static async Task<CheckoutResponse> ReadCheckoutAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<CheckoutResponse>(JsonOptions))!;

    private static CheckoutRequest NewCheckoutRequest() => new(SeededCustomerId, SeededOneTimeProductId, null);

    // Creates a new idempotency key.
    private static string NewKey() => Guid.NewGuid().ToString();
}
