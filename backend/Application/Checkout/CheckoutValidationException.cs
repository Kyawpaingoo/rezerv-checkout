namespace Application.Checkout;

// The checkout request refers to something that doesn't exist or isn't the customer's: an unknown
// customer or product, or a saved card that belongs to someone else. Returned as HTTP 400, and the
// message is shown to the client, so it must not contain anything internal.
public class CheckoutValidationException(string message) : Exception(message);
