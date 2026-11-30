using Application.Payments;

namespace Application.Abstractions.IServices;

// The payment provider seen from Application. Exactly one implementation is registered in Infra,
// so another provider can be added there without changing checkout or notification code.
public interface IPaymentGateway
{
    // Stored on each transaction (payment_provider) so we always know which provider handled it.
    string ProviderName { get; }

    // Asks the provider for a payment session (2C2P: Payment Token). Business declines come back
    // with IsSuccess = false; PaymentGatewayException means the provider could not be reached or trusted.
    Task<PaymentSessionResult> CreatePaymentSessionAsync(PaymentSessionRequest request, CancellationToken cancellationToken);

    // Charges a saved card with the session's payment token, without a hosted page (2C2P: Do Payment).
    // PaymentGatewayException means we don't know whether the card was charged.
    Task<SavedCardPaymentResult> PaySavedCardAsync(SavedCardPaymentRequest request, CancellationToken ct);

    // Asks the provider for the verified outcome of an invoice (2C2P: Payment Inquiry). Throws
    // PaymentGatewayException when the call fails or the answer's signature can't be verified.
    Task<PaymentResult> InquireAsync(string invoiceNo, CancellationToken ct);

    // Readable name of one of the provider's payment channel codes, for display (2C2P: MA -> Mastercard).
    // An unknown code is returned unchanged.
    string GetPaymentMethodName(string channelCode);

    // Verifies the provider's signed payment result (2C2P: the backend notification JWT) and maps it.
    // Throws PaymentNotificationException when it can't be verified or read.
    Task<PaymentResult> ReadPaymentResultAsync(string payload, CancellationToken ct);
}
