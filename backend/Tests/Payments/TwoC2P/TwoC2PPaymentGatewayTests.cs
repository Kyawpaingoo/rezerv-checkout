using System.Net;
using System.Text;
using System.Text.Json;
using Application.Payments;
using Infra.Payments.TwoC2P;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Tests.Payments.TwoC2P;

public class TwoC2PPaymentGatewayTests
{
    private const string InvoiceNo = "INV20261128000001";
    private const string SavedCardToken = "20052010380915759367";

    private static readonly TwoC2POptions Settings = new()
    {
        BaseUrl = "https://sandbox.test/payment/4.3/",
        MerchantId = "TESTMERCHANT",
        SecretKey = "unit-test-secret-key-not-a-real-credential",
        FrontendReturnUrl = "http://localhost:3000/payment/return",
        BackendReturnUrl = "https://tunnel.test/api/payments/2c2p/notification"
    };

    private readonly TwoC2PJwt jwt = new(Options.Create(Settings));

    [Fact]
    public async Task AnyMethod_SendsTheCommonFieldsAndNoChannelRestriction()
    {
        var (gateway, handler) = CreateGateway(SignedSuccessResponse);

        await gateway.CreatePaymentSessionAsync(Request(PaymentSessionMode.AnyMethod), CancellationToken.None);

        var sent = await ReadSentPayloadAsync(handler);
        Assert.Equal(new Uri("https://sandbox.test/payment/4.3/paymentToken"), handler.LastRequestUri);
        Assert.Equal("TESTMERCHANT", sent.GetProperty("merchantID").GetString());
        Assert.Equal(InvoiceNo, sent.GetProperty("invoiceNo").GetString());
        Assert.Equal("Monthly Membership", sent.GetProperty("description").GetString());
        Assert.Equal(49.90m, sent.GetProperty("amount").GetDecimal());
        Assert.Equal("SGD", sent.GetProperty("currencyCode").GetString());
        Assert.Equal($"http://localhost:3000/payment/return?invoiceNo={InvoiceNo}", sent.GetProperty("frontendReturnUrl").GetString());
        Assert.Equal(Settings.BackendReturnUrl, sent.GetProperty("backendReturnUrl").GetString());
        Assert.False(sent.TryGetProperty("paymentChannel", out _));
        Assert.False(sent.TryGetProperty("tokenize", out _));
        Assert.False(sent.TryGetProperty("customerToken", out _));
    }

    [Fact]
    public async Task CardWithSaveOption_RestrictsToCardsAndAsksToTokenize()
    {
        var (gateway, handler) = CreateGateway(SignedSuccessResponse);

        await gateway.CreatePaymentSessionAsync(Request(PaymentSessionMode.CardWithSaveOption), CancellationToken.None);

        var sent = await ReadSentPayloadAsync(handler);
        Assert.Equal("CC", Assert.Single(sent.GetProperty("paymentChannel").EnumerateArray()).GetString());
        Assert.True(sent.GetProperty("tokenize").GetBoolean());
        Assert.False(sent.TryGetProperty("customerToken", out _));
    }

    [Fact]
    public async Task SavedCard_SendsTheCustomerTokenWithout3DS()
    {
        var (gateway, handler) = CreateGateway(SignedSuccessResponse);

        await gateway.CreatePaymentSessionAsync(
            Request(PaymentSessionMode.SavedCard, SavedCardToken), CancellationToken.None);

        var sent = await ReadSentPayloadAsync(handler);
        Assert.Equal("CC", Assert.Single(sent.GetProperty("paymentChannel").EnumerateArray()).GetString());
        Assert.Equal(SavedCardToken, Assert.Single(sent.GetProperty("customerToken").EnumerateArray()).GetString());
        Assert.True(sent.GetProperty("customerTokenOnly").GetBoolean());
        Assert.Equal("N", sent.GetProperty("request3DS").GetString());
        Assert.False(sent.TryGetProperty("tokenize", out _));
    }

    [Fact]
    public async Task SavedCard_WithoutAToken_ThrowsBeforeCalling2C2P()
    {
        var (gateway, handler) = CreateGateway(SignedSuccessResponse);

        await Assert.ThrowsAsync<ArgumentException>(() => gateway.CreatePaymentSessionAsync(
            Request(PaymentSessionMode.SavedCard, savedCardToken: null), CancellationToken.None));
        Assert.Null(handler.LastRequestUri);
    }

    [Fact]
    public async Task SignedSuccessResponse_ReturnsTheTokenAndRedirectUrl()
    {
        var (gateway, _) = CreateGateway(SignedSuccessResponse);

        var result = await gateway.CreatePaymentSessionAsync(Request(PaymentSessionMode.AnyMethod), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("payment-token-abc", result.PaymentToken);
        Assert.Equal("https://sandbox-pgw-ui.2c2p.com/payment/4.3/#/token/abc", result.RedirectUrl);
        Assert.Equal("0000", result.RespCode);
        Assert.Equal("2C2P", gateway.ProviderName);
    }

    [Fact]
    public async Task SignedRejection_ReturnsAFailedResult()
    {
        var (gateway, _) = CreateGateway(() => SignedResponse(new PaymentTokenResponse { RespCode = "9009", RespDesc = "Amount is invalid" }));

        var result = await gateway.CreatePaymentSessionAsync(Request(PaymentSessionMode.AnyMethod), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Null(result.RedirectUrl);
        Assert.Equal("9009", result.RespCode);
        Assert.Equal("Amount is invalid", result.RespDesc);
    }

    [Fact]
    public async Task UnsignedErrorResponse_ReturnsAFailedResult()
    {
        var (gateway, _) = CreateGateway(() => JsonResponse("""{"respCode":"9015","respDesc":"Existing Invoice Number"}"""));

        var result = await gateway.CreatePaymentSessionAsync(Request(PaymentSessionMode.AnyMethod), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("9015", result.RespCode);
        Assert.Equal("Existing Invoice Number", result.RespDesc);
    }

    [Fact]
    public async Task PayloadSignedWithAnotherKey_Throws()
    {
        var otherJwt = new TwoC2PJwt(Options.Create(new TwoC2POptions { SecretKey = "attacker-secret-key-that-is-long-enough" }));
        var forged = otherJwt.Sign(new PaymentTokenResponse { PaymentToken = "forged", RespCode = "0000" });
        var (gateway, _) = CreateGateway(() => JsonResponse(JsonSerializer.Serialize(new { payload = forged })));

        await Assert.ThrowsAsync<PaymentGatewayException>(
            () => gateway.CreatePaymentSessionAsync(Request(PaymentSessionMode.AnyMethod), CancellationToken.None));
    }

    [Fact]
    public async Task ServerError_Throws()
    {
        var (gateway, _) = CreateGateway(() => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        await Assert.ThrowsAsync<PaymentGatewayException>(
            () => gateway.CreatePaymentSessionAsync(Request(PaymentSessionMode.AnyMethod), CancellationToken.None));
    }

    [Fact]
    public async Task Timeout_Throws()
    {
        var handler = new StubHttpMessageHandler(async cancellationToken =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var gateway = CreateGateway(handler, TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAsync<PaymentGatewayException>(
            () => gateway.CreatePaymentSessionAsync(Request(PaymentSessionMode.AnyMethod), CancellationToken.None));
    }

    private static PaymentSessionRequest Request(PaymentSessionMode mode, string? savedCardToken = null) =>
        new(InvoiceNo, "Monthly Membership", 49.90m, "SGD", mode, savedCardToken);

    private (TwoC2PPaymentGateway Gateway, StubHttpMessageHandler Handler) CreateGateway(Func<HttpResponseMessage> respond)
    {
        var handler = new StubHttpMessageHandler(_ => Task.FromResult(respond()));
        return (CreateGateway(handler, TimeSpan.FromSeconds(5)), handler);
    }

    private TwoC2PPaymentGateway CreateGateway(StubHttpMessageHandler handler, TimeSpan timeout)
    {
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(Settings.BaseUrl), Timeout = timeout };
        return new TwoC2PPaymentGateway(httpClient, jwt, Options.Create(Settings), NullLogger<TwoC2PPaymentGateway>.Instance);
    }

    // The request body is { "payload": "<JWT>" }; verify and decode the JWT the gateway signed.
    private async Task<JsonElement> ReadSentPayloadAsync(StubHttpMessageHandler handler)
    {
        var envelope = JsonDocument.Parse(handler.LastRequestBody).RootElement;
        return await jwt.ReadAsync<JsonElement>(envelope.GetProperty("payload").GetString()!);
    }

    private HttpResponseMessage SignedSuccessResponse() => SignedResponse(new PaymentTokenResponse
    {
        WebPaymentUrl = "https://sandbox-pgw-ui.2c2p.com/payment/4.3/#/token/abc",
        PaymentToken = "payment-token-abc",
        RespCode = "0000",
        RespDesc = "Success"
    });

    private HttpResponseMessage SignedResponse(PaymentTokenResponse response) =>
        JsonResponse(JsonSerializer.Serialize(new { payload = jwt.Sign(response) }));

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}
