using System.Net.Http.Json;
using System.Text.Json;
using Application.Abstractions.IServices;
using Application.Payments;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infra.Payments.TwoC2P;

// IPaymentGateway implementation for the 2C2P Payment API v4.3.
internal sealed class TwoC2PPaymentGateway : IPaymentGateway
{
    public const string Name = "2C2P";

    private const string PaymentTokenPath = "paymentToken";
    private const string DoPaymentPath = "payment";
    private const string PaymentInquiryPath = "paymentInquiry";
    private const string CreditCardChannel = "CC";
    private const string ThreeDSecureDisabled = "N";
    private const string Locale = "en";

    private readonly HttpClient _httpClient;
    private readonly TwoC2PJwt _jwt;
    private readonly TwoC2POptions _settings;
    private readonly ILogger<TwoC2PPaymentGateway> _logger;

    public TwoC2PPaymentGateway(
        HttpClient httpClient,
        TwoC2PJwt jwt,
        IOptions<TwoC2POptions> options,
        ILogger<TwoC2PPaymentGateway> logger)
    {
        _httpClient = httpClient;
        _jwt = jwt;
        _settings = options.Value;
        _logger = logger;
    }

    public string ProviderName => Name;

    // Requests a Payment Token; no retry here, checkout handles failures.
    public async Task<PaymentSessionResult> CreatePaymentSessionAsync(
        PaymentSessionRequest request, CancellationToken cancellationToken)
    {
        var tokenRequest = BuildPaymentTokenRequest(request);

        try
        {
            var envelope = await PostSignedAsync(PaymentTokenPath, tokenRequest, cancellationToken);

            if (envelope.Payload is null)
            {
                // Unsigned rejection: safe to treat as a failure.
                return LogAndReturnFailure(request.InvoiceNo, envelope.RespCode, envelope.RespDesc);
            }

            var response = await _jwt.ReadAsync<PaymentTokenResponse>(envelope.Payload);
            if (response.RespCode != TwoC2PResponseCodes.Success || string.IsNullOrEmpty(response.PaymentToken))
            {
                return LogAndReturnFailure(request.InvoiceNo, response.RespCode, response.RespDesc);
            }

            _logger.LogInformation("2C2P payment token created for {InvoiceNo}", request.InvoiceNo);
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

    // Charges a saved card with Do Payment.
    public async Task<SavedCardPaymentResult> PaySavedCardAsync(SavedCardPaymentRequest request, CancellationToken ct)
    {
        var doPaymentRequest = new DoPaymentRequest
        {
            PaymentToken = request.PaymentToken,
            Payment = new DoPaymentDetails
            {
                Code = new DoPaymentCode { ChannelCode = CreditCardChannel },
                Data = new DoPaymentData { CustomerToken = request.SavedCardToken }
            },
            Locale = Locale
        };

        var response = await PostJsonAsync<DoPaymentRequest, DoPaymentResponse>(DoPaymentPath, doPaymentRequest, ct);
        var respCode = response.RespCode ?? TwoC2PResponseCodes.Unknown;
        var respDesc = response.RespDesc ?? string.Empty;

        _logger.LogInformation("2C2P Do Payment for {InvoiceNo} answered {RespCode} {RespDesc}",
            request.InvoiceNo, respCode, respDesc);

        if (respCode != TwoC2PResponseCodes.RedirectRequired)
        {
            // Any other code: the caller confirms with Payment Inquiry.
            return new SavedCardPaymentResult(respCode, respDesc, RedirectUrl: null);
        }

        // The 3-D Secure URL must be absolute https.
        if (!Uri.TryCreate(response.Data, UriKind.Absolute, out var threeDSecureUrl)
            || threeDSecureUrl.Scheme != Uri.UriSchemeHttps)
        {
            throw new PaymentGatewayException("2C2P asked for a 3-D Secure redirect without a valid URL.");
        }

        return new SavedCardPaymentResult(respCode, respDesc, threeDSecureUrl.AbsoluteUri);
    }

    // Asks Payment Inquiry for an invoice's result.
    public async Task<PaymentResult> InquireAsync(string invoiceNo, CancellationToken ct)
    {
        var inquiryRequest = new PaymentInquiryRequest
        {
            MerchantId = _settings.MerchantId,
            InvoiceNo = invoiceNo,
            Locale = Locale
        };

        var envelope = await PostSignedAsync(PaymentInquiryPath, inquiryRequest, ct);
        if (envelope.Payload is null)
        {
            // An unsigned answer cannot settle the payment.
            throw new PaymentGatewayException(
                $"2C2P Payment Inquiry was rejected without a signed result ({envelope.RespCode} {envelope.RespDesc}).");
        }

        PaymentResultPayload response;
        try
        {
            response = await _jwt.ReadAsync<PaymentResultPayload>(envelope.Payload);
        }
        catch (JsonException ex)
        {
            throw new PaymentGatewayException("2C2P Payment Inquiry result could not be read.", ex);
        }

        // Missing fields (e.g. no amount) cannot be trusted.
        var result = ToPaymentResult(response)
            ?? throw new PaymentGatewayException(
                $"2C2P Payment Inquiry result is missing required fields ({response.RespCode} {response.RespDesc}).");

        _logger.LogInformation("2C2P Payment Inquiry for {InvoiceNo} answered {RespCode} {RespDesc}",
            invoiceNo, result.RespCode, result.RespDesc);

        return result;
    }

    // Returns a readable name for a channel code.
    public string GetPaymentMethodName(string channelCode) => TwoC2PPaymentChannels.GetName(channelCode);

    // Verifies and reads a backend notification payload.
    public async Task<PaymentResult> ReadPaymentResultAsync(string payload, CancellationToken ct)
    {
        PaymentResultPayload response;
        try
        {
            response = await _jwt.ReadAsync<PaymentResultPayload>(payload);
        }
        catch (Exception ex) when (ex is PaymentGatewayException or JsonException)
        {
            // A bad signature rejects the caller.
            throw new PaymentNotificationException("2C2P payment result could not be verified.", ex);
        }

        return ToPaymentResult(response)
            ?? throw new PaymentNotificationException("2C2P payment result is missing required fields.");
    }

    #region Private Methods
    // Maps a 2C2P payload to a PaymentResult; null if required fields are missing.
    private static PaymentResult? ToPaymentResult(PaymentResultPayload response)
    {
        if (response.InvoiceNo is null || response.Amount is null
            || response.CurrencyCode is null || response.RespCode is null)
        {
            return null;
        }

        return new PaymentResult(
            response.InvoiceNo,
            response.Amount.Value,
            response.CurrencyCode,
            TwoC2PResponseCodes.ToOutcome(response.RespCode),
            response.RespCode,
            response.RespDesc ?? string.Empty,
            response.ChannelCode,
            response.AccountNo,
            response.TranRef,
            response.CustomerToken);
    }

    // Builds the Payment Token request for the session mode.
    private PaymentTokenRequest BuildPaymentTokenRequest(PaymentSessionRequest request)
    {
        var tokenRequest = new PaymentTokenRequest
        {
            MerchantId = _settings.MerchantId,
            InvoiceNo = request.InvoiceNo,
            Description = request.Description,
            Amount = request.Amount,
            CurrencyCode = request.Currency,
            FrontendReturnUrl = $"{_settings.FrontendReturnUrl}?invoiceNo={Uri.EscapeDataString(request.InvoiceNo)}",
            BackendReturnUrl = _settings.BackendReturnUrl
        };

        return request.Mode switch
        {
            // Show every payment method.
            PaymentSessionMode.AnyMethod => tokenRequest,

            // Cards only, with the save-card option.
            PaymentSessionMode.CardWithSaveOption => tokenRequest with
            {
                PaymentChannel = [CreditCardChannel],
                Tokenize = true
            },

            // Saved card token only, no hosted page.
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

    // Returns the saved card token or throws if missing.
    private static string RequireSavedCardToken(PaymentSessionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SavedCardToken))
        {
            throw new ArgumentException("A saved card token is required for a saved-card payment.", nameof(request));
        }

        return request.SavedCardToken;
    }

    // Posts a signed JWT payload and returns the envelope.
    private Task<TwoC2PEnvelope> PostSignedAsync<T>(string path, T payload, CancellationToken cancellationToken)
    {
        var body = new TwoC2PEnvelope { Payload = _jwt.Sign(payload) };
        return PostJsonAsync<TwoC2PEnvelope, TwoC2PEnvelope>(path, body, cancellationToken);
    }

    // Posts JSON and maps HTTP errors to PaymentGatewayException.
    private async Task<TResponse> PostJsonAsync<TRequest, TResponse>(
        string path, TRequest body, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(path, body, TwoC2PJson.Options, cancellationToken);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<TResponse>(TwoC2PJson.Options, cancellationToken)
                ?? throw new PaymentGatewayException($"2C2P returned an empty response to {path}.");
        }
        catch (HttpRequestException ex)
        {
            throw new PaymentGatewayException($"2C2P request to {path} failed.", ex);
        }
        catch (JsonException ex)
        {
            throw new PaymentGatewayException($"2C2P returned a response to {path} that could not be read.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient timeout, not a caller cancel.
            throw new PaymentGatewayException($"2C2P request to {path} timed out.", ex);
        }
    }

    // Logs a rejected Payment Token and returns a failed result.
    private PaymentSessionResult LogAndReturnFailure(string invoiceNo, string? respCode, string? respDesc)
    {
        var code = respCode ?? TwoC2PResponseCodes.Unknown;
        var description = respDesc ?? string.Empty;

        _logger.LogWarning("2C2P payment token rejected for {InvoiceNo}: {RespCode} {RespDesc}",
            invoiceNo, code, description);

        return new PaymentSessionResult(IsSuccess: false, PaymentToken: null, RedirectUrl: null, code, description);
    }
    #endregion
}
