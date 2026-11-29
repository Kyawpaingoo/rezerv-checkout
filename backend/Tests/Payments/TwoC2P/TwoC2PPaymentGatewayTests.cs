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

    [Fact]
    public async Task ReadPaymentResult_SignedSuccess_MapsTheFields()
    {
        var (gateway, _) = CreateGateway(SignedSuccessResponse);
        var payload = jwt.Sign(NotificationPayload(respCode: "0000"));

        var result = await gateway.ReadPaymentResultAsync(payload, CancellationToken.None);

        Assert.Equal(PaymentOutcome.Succeeded, result.Outcome);
        Assert.Equal(InvoiceNo, result.InvoiceNo);
        Assert.Equal(49.90m, result.Amount);
        Assert.Equal("SGD", result.Currency);
        Assert.Equal("CC", result.PaymentChannel);
        Assert.Equal("411111XXXXXX1111", result.MaskedCardNo);
        Assert.Equal("tran-ref-1", result.ProviderRef);
        Assert.Equal(SavedCardToken, result.CustomerToken);
    }

    [Fact]
    public async Task ReadPaymentResult_SignedDecline_IsNotSuccess()
    {
        var (gateway, _) = CreateGateway(SignedSuccessResponse);
        var payload = jwt.Sign(NotificationPayload(respCode: "4005"));

        var result = await gateway.ReadPaymentResultAsync(payload, CancellationToken.None);

        Assert.Equal(PaymentOutcome.Failed, result.Outcome);
        Assert.Equal("4005", result.RespCode);
    }

    [Fact]
    public async Task ReadPaymentResult_SignedWithAnotherKey_IsRejected()
    {
        var (gateway, _) = CreateGateway(SignedSuccessResponse);
        var otherJwt = new TwoC2PJwt(Options.Create(new TwoC2POptions { SecretKey = "attacker-secret-key-that-is-long-enough" }));
        var forged = otherJwt.Sign(NotificationPayload(respCode: "0000"));

        await Assert.ThrowsAsync<PaymentNotificationException>(
            () => gateway.ReadPaymentResultAsync(forged, CancellationToken.None));
    }

    [Theory]
    [InlineData("not-a-jwt")]
    [InlineData("")]
    public async Task ReadPaymentResult_Garbage_IsRejected(string payload)
    {
        var (gateway, _) = CreateGateway(SignedSuccessResponse);

        await Assert.ThrowsAsync<PaymentNotificationException>(
            () => gateway.ReadPaymentResultAsync(payload, CancellationToken.None));
    }

    [Theory]
    [InlineData("MA", "Mastercard")]
    [InlineData("VI", "Visa")]
    [InlineData("JC", "JCB")]
    [InlineData("CC", "Credit / debit card")]
    [InlineData("PNQR", "PayNow")]
    [InlineData("GRAB", "GrabPay")]
    [InlineData("ma", "Mastercard")]
    [InlineData("NEWCODE", "NEWCODE")]
    public void GetPaymentMethodName_NamesTheChannelCode(string channelCode, string expected)
    {
        var (gateway, _) = CreateGateway(SignedSuccessResponse);

        Assert.Equal(expected, gateway.GetPaymentMethodName(channelCode));
    }

    [Fact]
    public async Task ReadPaymentResult_MissingRequiredFields_IsRejected()
    {
        var (gateway, _) = CreateGateway(SignedSuccessResponse);
        var payload = jwt.Sign(new PaymentResultPayload { InvoiceNo = InvoiceNo, RespCode = "0000" });

        await Assert.ThrowsAsync<PaymentNotificationException>(
            () => gateway.ReadPaymentResultAsync(payload, CancellationToken.None));
    }

    [Fact]
    public async Task PaySavedCard_SendsPlainJsonWithTheTokenAndCardChannel()
    {
        var (gateway, handler) = CreateGateway(() => DoPaymentResponse("2000", data: null));

        await gateway.PaySavedCardAsync(SavedCardRequest(), CancellationToken.None);

        Assert.Equal(new Uri("https://sandbox.test/payment/4.3/payment"), handler.LastRequestUri);
        var sent = JsonDocument.Parse(handler.LastRequestBody).RootElement;
        Assert.False(sent.TryGetProperty("payload", out _));
        Assert.Equal("payment-token-abc", sent.GetProperty("paymentToken").GetString());
        var payment = sent.GetProperty("payment");
        Assert.Equal("CC", payment.GetProperty("code").GetProperty("channelCode").GetString());
        Assert.Equal(SavedCardToken, payment.GetProperty("data").GetProperty("customerToken").GetString());
    }

    [Fact]
    public async Task PaySavedCard_Completed_HasNoRedirect()
    {
        var (gateway, _) = CreateGateway(() => DoPaymentResponse("2000", data: null));

        var result = await gateway.PaySavedCardAsync(SavedCardRequest(), CancellationToken.None);

        Assert.Equal("2000", result.RespCode);
        Assert.Null(result.RedirectUrl);
    }

    [Fact]
    public async Task PaySavedCard_RedirectRequired_ReturnsThe3DSecureUrl()
    {
        const string threeDSecureUrl = "https://sandbox-pgw.2c2p.com/pgw/authenticate/abc";
        var (gateway, _) = CreateGateway(() => DoPaymentResponse("1001", threeDSecureUrl));

        var result = await gateway.PaySavedCardAsync(SavedCardRequest(), CancellationToken.None);

        Assert.Equal(threeDSecureUrl, result.RedirectUrl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not a url")]
    [InlineData("http://insecure.test/3ds")]
    public async Task PaySavedCard_RedirectRequiredWithoutAnHttpsUrl_Throws(string? data)
    {
        var (gateway, _) = CreateGateway(() => DoPaymentResponse("1001", data));

        await Assert.ThrowsAsync<PaymentGatewayException>(
            () => gateway.PaySavedCardAsync(SavedCardRequest(), CancellationToken.None));
    }

    [Fact]
    public async Task PaySavedCard_ServerError_Throws()
    {
        var (gateway, _) = CreateGateway(() => new HttpResponseMessage(HttpStatusCode.BadGateway));

        await Assert.ThrowsAsync<PaymentGatewayException>(
            () => gateway.PaySavedCardAsync(SavedCardRequest(), CancellationToken.None));
    }

    [Fact]
    public async Task Inquire_SendsASignedRequestForTheInvoice()
    {
        var (gateway, handler) = CreateGateway(() => SignedResponse(NotificationPayload(respCode: "0000")));

        await gateway.InquireAsync(InvoiceNo, CancellationToken.None);

        Assert.Equal(new Uri("https://sandbox.test/payment/4.3/paymentInquiry"), handler.LastRequestUri);
        var sent = await ReadSentPayloadAsync(handler);
        Assert.Equal("TESTMERCHANT", sent.GetProperty("merchantID").GetString());
        Assert.Equal(InvoiceNo, sent.GetProperty("invoiceNo").GetString());
    }

    [Theory]
    [InlineData("0000", PaymentOutcome.Succeeded)]
    [InlineData("0001", PaymentOutcome.Pending)]
    [InlineData("2001", PaymentOutcome.Pending)]
    [InlineData("4005", PaymentOutcome.Failed)]
    public async Task Inquire_SignedResult_MapsTheOutcome(string respCode, PaymentOutcome expected)
    {
        var (gateway, _) = CreateGateway(() => SignedResponse(NotificationPayload(respCode)));

        var result = await gateway.InquireAsync(InvoiceNo, CancellationToken.None);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(49.90m, result.Amount);
        Assert.Equal("411111XXXXXX1111", result.MaskedCardNo);
    }

    [Fact]
    public async Task Inquire_SignedWithAnotherKey_Throws()
    {
        var otherJwt = new TwoC2PJwt(Options.Create(new TwoC2POptions { SecretKey = "attacker-secret-key-that-is-long-enough" }));
        var forged = otherJwt.Sign(NotificationPayload(respCode: "0000"));
        var (gateway, _) = CreateGateway(() => JsonResponse(JsonSerializer.Serialize(new { payload = forged })));

        await Assert.ThrowsAsync<PaymentGatewayException>(() => gateway.InquireAsync(InvoiceNo, CancellationToken.None));
    }

    [Fact]
    public async Task Inquire_UnsignedError_Throws()
    {
        var (gateway, _) = CreateGateway(() => JsonResponse("""{"respCode":"9042","respDesc":"Invalid merchant"}"""));

        await Assert.ThrowsAsync<PaymentGatewayException>(() => gateway.InquireAsync(InvoiceNo, CancellationToken.None));
    }

    [Fact]
    public async Task Inquire_ResultWithoutAmount_Throws()
    {
        var (gateway, _) = CreateGateway(() => SignedResponse(
            new PaymentResultPayload { InvoiceNo = InvoiceNo, RespCode = "2002", RespDesc = "Transaction not found" }));

        await Assert.ThrowsAsync<PaymentGatewayException>(() => gateway.InquireAsync(InvoiceNo, CancellationToken.None));
    }

    private static SavedCardPaymentRequest SavedCardRequest() => new(InvoiceNo, "payment-token-abc", SavedCardToken);

    private static HttpResponseMessage DoPaymentResponse(string respCode, string? data) =>
        JsonResponse(JsonSerializer.Serialize(new { channelCode = "CC", invoiceNo = InvoiceNo, data, respCode, respDesc = "desc" }));

    private static PaymentResultPayload NotificationPayload(string respCode) => new()
    {
        InvoiceNo = InvoiceNo,
        Amount = 49.90m,
        CurrencyCode = "SGD",
        ChannelCode = "CC",
        AccountNo = "411111XXXXXX1111",
        TranRef = "tran-ref-1",
        CustomerToken = SavedCardToken,
        RespCode = respCode,
        RespDesc = "Transaction is successful.",
    };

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

    private HttpResponseMessage SignedResponse<T>(T response) =>
        JsonResponse(JsonSerializer.Serialize(new { payload = jwt.Sign(response) }));

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}
