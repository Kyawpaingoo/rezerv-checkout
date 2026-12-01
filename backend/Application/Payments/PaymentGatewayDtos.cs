namespace Application.Payments;

// Provider-neutral request and result types used by IPaymentGateway.

// ---- Payment Token ----

// How the payment session should be set up.
public enum PaymentSessionMode
{
    // Hosted page with every payment method.
    AnyMethod,

    // Hosted page with cards only and the save-card option.
    CardWithSaveOption,

    // Charge a saved card without a hosted page.
    SavedCard
}

// Request for a payment session (Payment Token).
public record PaymentSessionRequest(
    string InvoiceNo,
    string Description,
    decimal Amount,
    string Currency,
    PaymentSessionMode Mode,
    string? SavedCardToken);

// Result of creating a payment session.
public record PaymentSessionResult(
    bool IsSuccess,
    string? PaymentToken,
    string? RedirectUrl,
    string RespCode,
    string RespDesc);

// ---- Saved card (Do Payment) ----

// Request to charge a saved card (Do Payment).
public record SavedCardPaymentRequest(
    string InvoiceNo,
    string PaymentToken,
    string SavedCardToken);

// First answer to a saved-card charge; RedirectUrl is set when 3-D Secure is needed.
public record SavedCardPaymentResult(
    string RespCode,
    string RespDesc,
    string? RedirectUrl);

// ---- Payment result (backend notification or Payment Inquiry) ----

// Final or pending outcome reported by the provider.
public enum PaymentOutcome
{
    Succeeded,
    Failed,
    Pending
}

// Verified payment result from a notification or Payment Inquiry.
public record PaymentResult(
    string InvoiceNo,
    decimal Amount,
    string Currency,
    PaymentOutcome Outcome,
    string RespCode,
    string RespDesc,
    string? PaymentChannel,
    string? MaskedCardNo,
    string? ProviderRef,
    string? CustomerToken);
