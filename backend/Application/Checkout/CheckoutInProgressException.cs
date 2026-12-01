namespace Application.Checkout;

// Same Idempotency-Key is still being processed (HTTP 409).
public class CheckoutInProgressException()
    : Exception("A checkout with this Idempotency-Key is still in progress. Retry shortly with the same key.");
