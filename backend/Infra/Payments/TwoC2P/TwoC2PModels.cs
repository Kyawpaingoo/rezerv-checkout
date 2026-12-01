using System.Text.Json;
using System.Text.Json.Serialization;

namespace Infra.Payments.TwoC2P;

// Shared JSON settings for 2C2P.
internal static class TwoC2PJson
{
    // camelCase and omit nulls, as 2C2P expects.
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}

// { "payload": "<JWT>" } wrapper; unsigned errors use respCode/respDesc.
internal sealed record TwoC2PEnvelope
{
    public string? Payload { get; init; }
    public string? RespCode { get; init; }
    public string? RespDesc { get; init; }
}

// Payment Token request (signed).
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

// Payment result from a notification or Payment Inquiry.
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

// Do Payment request (plain JSON) to charge a saved card.
internal sealed record DoPaymentRequest
{
    public required string PaymentToken { get; init; }
    public required DoPaymentDetails Payment { get; init; }
    public required string Locale { get; init; }
}

// Do Payment channel and data.
internal sealed record DoPaymentDetails
{
    public required DoPaymentCode Code { get; init; }
    public required DoPaymentData Data { get; init; }
}

// Do Payment channel code.
internal sealed record DoPaymentCode
{
    public required string ChannelCode { get; init; }
}

// Do Payment saved card token.
internal sealed record DoPaymentData
{
    public required string CustomerToken { get; init; }
}

// Do Payment response; Data is the 3-D Secure URL for respCode 1001.
internal sealed record DoPaymentResponse
{
    public string? ChannelCode { get; init; }
    public string? InvoiceNo { get; init; }
    public string? Data { get; init; }
    public string? RespCode { get; init; }
    public string? RespDesc { get; init; }
}

// Payment Inquiry request (signed).
internal sealed record PaymentInquiryRequest
{
    [JsonPropertyName("merchantID")]
    public required string MerchantId { get; init; }
    public required string InvoiceNo { get; init; }
    public required string Locale { get; init; }
}

// Payment Token response.
internal sealed record PaymentTokenResponse
{
    public string? WebPaymentUrl { get; init; }
    public string? PaymentToken { get; init; }
    public string? RespCode { get; init; }
    public string? RespDesc { get; init; }
}
