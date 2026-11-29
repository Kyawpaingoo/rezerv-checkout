namespace Application.Payments;

// The provider's verified report of how a payment ended. Both the backend notification and
// Payment Inquiry (saved card) produce it, so one recorder handles both.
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
