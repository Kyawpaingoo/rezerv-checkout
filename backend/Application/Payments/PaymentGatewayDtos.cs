namespace Application.Payments;

// The provider-neutral contract of IPaymentGateway, in the order checkout uses it:
// Payment Token, then (saved card only) Do Payment, then the result from a notification or Inquiry.

// ---- Payment Token ----

public enum PaymentSessionMode
{
    // OneTime product with a new payment method: hosted page shows every method.
    AnyMethod,

    // Recurring product with a new payment method: hosted page shows cards only, with the save-card option.
    CardWithSaveOption,

    // Pay with a card the customer saved before: no hosted page.
    SavedCard
}

// SavedCardToken is the provider's customer token and is required when Mode is SavedCard.
public record PaymentSessionRequest(
    string InvoiceNo,
    string Description,
    decimal Amount,
    string Currency,
    PaymentSessionMode Mode,
    string? SavedCardToken);

// RedirectUrl is the hosted payment page. RespCode and RespDesc are saved on the transaction.
public record PaymentSessionResult(
    bool IsSuccess,
    string? PaymentToken,
    string? RedirectUrl,
    string RespCode,
    string RespDesc);

// ---- Saved card (Do Payment) ----

// PaymentToken comes from the Payment Token call made for this invoice; SavedCardToken is the
// provider's customer token of the card the customer picked.
public record SavedCardPaymentRequest(
    string InvoiceNo,
    string PaymentToken,
    string SavedCardToken);

// The provider's first answer to charging a saved card. It never says the payment succeeded:
// RedirectUrl set means the bank wants 3-D Secure first; otherwise ask Payment Inquiry for the outcome.
public record SavedCardPaymentResult(
    string RespCode,
    string RespDesc,
    string? RedirectUrl);

// ---- Payment result (backend notification or Payment Inquiry) ----

// How the provider says a payment ended. Pending is a real answer, not a failure: the bank may still
// be processing, and marking it Failed would block the Succeeded that arrives later.
public enum PaymentOutcome
{
    Succeeded,
    Failed,
    Pending
}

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
