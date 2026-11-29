namespace Application.Payments;

// PaymentToken comes from the Payment Token call made for this invoice; SavedCardToken is the
// provider's customer token of the card the customer picked.
public record SavedCardPaymentRequest(
    string InvoiceNo,
    string PaymentToken,
    string SavedCardToken);
