using Application.Checkout;

namespace Application.Abstractions.IServices;

public interface ICheckoutService
{
    // A repeated idempotencyKey returns the original response without calling the payment provider again.
    Task<CheckoutResponse> CheckoutAsync(CheckoutRequest request, string idempotencyKey, CancellationToken ct);
}
