namespace Application.Checkout;

// Another request with the same Idempotency-Key is still being processed (it holds the lock, or its
// transaction has no payment session yet). Returned as HTTP 409. Retrying with the same key is safe:
// once the first request finishes, the retry gets its original response.
public class CheckoutInProgressException()
    : Exception("A checkout with this Idempotency-Key is still in progress. Retry shortly with the same key.");
