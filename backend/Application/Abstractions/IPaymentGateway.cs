using Application.Payments;

namespace Application.Abstractions;

// The payment provider seen from Application. Exactly one implementation is registered in Infra,
// so another provider can be added there without changing checkout or notification code.
public interface IPaymentGateway
{
    // Stored on each transaction (payment_provider) so we always know which provider handled it.
    string ProviderName { get; }

    // Asks the provider for a payment session (2C2P: Payment Token). Business declines come back
    // with IsSuccess = false; PaymentGatewayException means the provider could not be reached or trusted.
    Task<PaymentSessionResult> CreatePaymentSessionAsync(PaymentSessionRequest request, CancellationToken cancellationToken);
}
