using System.Text.Json;
using System.Text.Json.Serialization;

namespace Infra.Payments.TwoC2P;

internal static class TwoC2PJson
{
    // camelCase names to match 2C2P. Null optional fields are left out, so a OneTime request
    // has no paymentChannel at all (2C2P then shows every payment method).
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}

// Body of every 2C2P JWT call and response: { "payload": "<JWT>" }.
// On some errors 2C2P answers with a plain, unsigned { "respCode": ..., "respDesc": ... } instead.
internal sealed record TwoC2PEnvelope
{
    public string? Payload { get; init; }
    public string? RespCode { get; init; }
    public string? RespDesc { get; init; }
}

internal sealed record PaymentTokenRequest
{
    [JsonPropertyName("merchantID")]
    public required string MerchantId { get; init; }
    public required string InvoiceNo { get; init; }
    public required string Description { get; init; }
    public required decimal Amount { get; init; }
    public required string CurrencyCode { get; init; }
    public required string FrontendReturnUrl { get; init; }
    public required string BackendReturnUrl { get; init; }

    public string[]? PaymentChannel { get; init; }
    public bool? Tokenize { get; init; }
    public string[]? CustomerToken { get; init; }
    public bool? CustomerTokenOnly { get; init; }

    [JsonPropertyName("request3DS")]
    public string? Request3DS { get; init; }
}

// Decoded payload of a 2C2P payment result (backend notification or Payment Inquiry). Fields we don't use are ignored.
internal sealed record PaymentResultPayload
{
    public string? InvoiceNo { get; init; }
    public decimal? Amount { get; init; }
    public string? CurrencyCode { get; init; }
    public string? ChannelCode { get; init; }
    public string? AccountNo { get; init; }      // masked card, e.g. 411111XXXXXX1111
    public string? TranRef { get; init; }
    public string? CustomerToken { get; init; }  // only when the customer ticked "save card"
    public string? RespCode { get; init; }
    public string? RespDesc { get; init; }
}

// Do Payment (Direct API): plain JSON, unlike every other 2C2P call. Charges the saved card behind
// customerToken, using the paymentToken created for this invoice.
internal sealed record DoPaymentRequest
{
    public required string PaymentToken { get; init; }
    public required DoPaymentDetails Payment { get; init; }
    public required string Locale { get; init; }
}

internal sealed record DoPaymentDetails
{
    public required DoPaymentCode Code { get; init; }
    public required DoPaymentData Data { get; init; }
}

internal sealed record DoPaymentCode
{
    public required string ChannelCode { get; init; }
}

internal sealed record DoPaymentData
{
    public required string CustomerToken { get; init; }
}

// For respCode 1001, Data holds the 3-D Secure page the browser must be sent to.
internal sealed record DoPaymentResponse
{
    public string? ChannelCode { get; init; }
    public string? InvoiceNo { get; init; }
    public string? Data { get; init; }
    public string? RespCode { get; init; }
    public string? RespDesc { get; init; }
}

// Payment Inquiry request (signed). The answer is a PaymentResultPayload, the same as the notification.
internal sealed record PaymentInquiryRequest
{
    [JsonPropertyName("merchantID")]
    public required string MerchantId { get; init; }
    public required string InvoiceNo { get; init; }
    public required string Locale { get; init; }
}

internal sealed record PaymentTokenResponse
{
    public string? WebPaymentUrl { get; init; }
    public string? PaymentToken { get; init; }
    public string? RespCode { get; init; }
    public string? RespDesc { get; init; }
}
