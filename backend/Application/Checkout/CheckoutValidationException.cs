namespace Application.Checkout;

// Invalid checkout request (HTTP 400); message is shown to the client.
public class CheckoutValidationException(string message) : Exception(message);
