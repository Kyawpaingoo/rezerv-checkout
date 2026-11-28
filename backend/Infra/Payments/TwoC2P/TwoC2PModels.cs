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

internal sealed record PaymentTokenResponse
{
    public string? WebPaymentUrl { get; init; }
    public string? PaymentToken { get; init; }
    public string? RespCode { get; init; }
    public string? RespDesc { get; init; }
}
