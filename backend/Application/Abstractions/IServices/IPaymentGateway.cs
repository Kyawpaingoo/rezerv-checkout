using Application.Payments;

namespace Application.Abstractions.IServices;

// Payment provider abstraction used by Application.
public interface IPaymentGateway
{
    // Provider name stored on each transaction.
    string ProviderName { get; }

    // Creates a payment session (2C2P Payment Token).
    Task<PaymentSessionResult> CreatePaymentSessionAsync(PaymentSessionRequest request, CancellationToken cancellationToken);

    // Charges a saved card (2C2P Do Payment).
    Task<SavedCardPaymentResult> PaySavedCardAsync(SavedCardPaymentRequest request, CancellationToken ct);

    // Gets the verified outcome of an invoice (2C2P Payment Inquiry).
    Task<PaymentResult> InquireAsync(string invoiceNo, CancellationToken ct);

    // Converts a channel code to a readable name, e.g. MA -> Mastercard.
    string GetPaymentMethodName(string channelCode);

    // Verifies and reads a signed backend notification.
    Task<PaymentResult> ReadPaymentResultAsync(string payload, CancellationToken ct);
}
