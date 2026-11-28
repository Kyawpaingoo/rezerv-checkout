namespace Application.Payments;

// SavedCardToken is the provider's customer token and is required when Mode is SavedCard.
public record PaymentSessionRequest(
    string InvoiceNo,
    string Description,
    decimal Amount,
    string Currency,
    PaymentSessionMode Mode,
    string? SavedCardToken);
