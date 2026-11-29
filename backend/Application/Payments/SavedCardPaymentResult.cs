namespace Application.Payments;

// The provider's first answer to charging a saved card. It never says the payment succeeded:
// RedirectUrl set means the bank wants 3-D Secure first; otherwise ask Payment Inquiry for the outcome.
public record SavedCardPaymentResult(
    string RespCode,
    string RespDesc,
    string? RedirectUrl);
