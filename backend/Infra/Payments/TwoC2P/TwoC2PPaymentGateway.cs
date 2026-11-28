using System.Net.Http.Json;
using System.Text.Json;
using Application.Abstractions;
using Application.Payments;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infra.Payments.TwoC2P;

// 2C2P Payment API v4.3. Called through a typed HttpClient (BaseAddress = TwoC2POptions.BaseUrl).
internal sealed class TwoC2PPaymentGateway(
    HttpClient httpClient,
    TwoC2PJwt jwt,
    IOptions<TwoC2POptions> options,
    ILogger<TwoC2PPaymentGateway> logger) : IPaymentGateway
{
    public const string Name = "2C2P";

    private const string PaymentTokenPath = "paymentToken";
    private const string CreditCardChannel = "CC";
    private const string ThreeDSecureDisabled = "N";

    private readonly TwoC2POptions settings = options.Value;

    public string ProviderName => Name;

    // No automatic retry here: checkout decides what happens after a failure, because it owns the
    // idempotency rules (a blind retry would ask 2C2P twice for the same invoiceNo).
    public async Task<PaymentSessionResult> CreatePaymentSessionAsync(
        PaymentSessionRequest request, CancellationToken cancellationToken)
    {
        var tokenRequest = BuildPaymentTokenRequest(request);

        try
        {
            var envelope = await PostSignedAsync(PaymentTokenPath, tokenRequest, cancellationToken);

            if (envelope.Payload is null)
            {
                // Unsigned body: 2C2P rejected the request before creating a token. It is safe to act on
                // without a signature because we only ever treat it as a failure, never as a success.
                return LogAndReturnFailure(request.InvoiceNo, envelope.RespCode, envelope.RespDesc);
            }

            var response = await jwt.ReadAsync<PaymentTokenResponse>(envelope.Payload);
            if (response.RespCode != TwoC2PResponseCodes.Success || string.IsNullOrEmpty(response.PaymentToken))
            {
                return LogAndReturnFailure(request.InvoiceNo, response.RespCode, response.RespDesc);
            }

            logger.LogInformation("2C2P payment token created for {InvoiceNo}", request.InvoiceNo);
            return new PaymentSessionResult(
                IsSuccess: true,
                response.PaymentToken,
                response.WebPaymentUrl,
                response.RespCode,
                response.RespDesc ?? string.Empty);
        }
        catch (JsonException ex)
        {
            throw new PaymentGatewayException("2C2P returned a response that could not be read.", ex);
        }
    }

    private PaymentTokenRequest BuildPaymentTokenRequest(PaymentSessionRequest request)
    {
        var tokenRequest = new PaymentTokenRequest
        {
            MerchantId = settings.MerchantId,
            InvoiceNo = request.InvoiceNo,
            Description = request.Description,
            Amount = request.Amount,
            CurrencyCode = request.Currency,
            FrontendReturnUrl = $"{settings.FrontendReturnUrl}?invoiceNo={Uri.EscapeDataString(request.InvoiceNo)}",
            BackendReturnUrl = settings.BackendReturnUrl
        };

        return request.Mode switch
        {
            // No paymentChannel: the hosted page shows every method enabled for the merchant.
            PaymentSessionMode.AnyMethod => tokenRequest,

            // Card only, with the save-card checkbox; 2C2P returns a customerToken in the notification.
            PaymentSessionMode.CardWithSaveOption => tokenRequest with
            {
                PaymentChannel = [CreditCardChannel],
                Tokenize = true
            },

            // Pay with the stored token only; no hosted page and no 3DS challenge.
            PaymentSessionMode.SavedCard => tokenRequest with
            {
                PaymentChannel = [CreditCardChannel],
                CustomerToken = [RequireSavedCardToken(request)],
                CustomerTokenOnly = true,
                Request3DS = ThreeDSecureDisabled
            },

            _ => throw new ArgumentOutOfRangeException(nameof(request), request.Mode, "Unknown payment session mode.")
        };
    }

    private static string RequireSavedCardToken(PaymentSessionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SavedCardToken))
        {
            throw new ArgumentException("A saved card token is required for a saved-card payment.", nameof(request));
        }

        return request.SavedCardToken;
    }

    private async Task<TwoC2PEnvelope> PostSignedAsync<T>(string path, T payload, CancellationToken cancellationToken)
    {
        var body = new TwoC2PEnvelope { Payload = jwt.Sign(payload) };

        try
        {
            using var response = await httpClient.PostAsJsonAsync(path, body, TwoC2PJson.Options, cancellationToken);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<TwoC2PEnvelope>(TwoC2PJson.Options, cancellationToken)
                ?? throw new PaymentGatewayException("2C2P returned an empty response.");
        }
        catch (HttpRequestException ex)
        {
            throw new PaymentGatewayException($"2C2P request to {path} failed.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient reports its own timeout as a cancellation; only a real caller cancel should pass through.
            throw new PaymentGatewayException($"2C2P request to {path} timed out.", ex);
        }
    }

    private PaymentSessionResult LogAndReturnFailure(string invoiceNo, string? respCode, string? respDesc)
    {
        var code = respCode ?? TwoC2PResponseCodes.Unknown;
        var description = respDesc ?? string.Empty;

        logger.LogWarning("2C2P payment token rejected for {InvoiceNo}: {RespCode} {RespDesc}",
            invoiceNo, code, description);

        return new PaymentSessionResult(IsSuccess: false, PaymentToken: null, RedirectUrl: null, code, description);
    }
}
