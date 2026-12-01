using Application.Checkout;

namespace Application.Abstractions.IServices;

// Starts payments for a customer and product.
public interface ICheckoutService
{
    // Starts a checkout; a repeated idempotency key replays the original response.
    Task<CheckoutResponse> CheckoutAsync(CheckoutRequest request, string idempotencyKey, CancellationToken ct);
}
