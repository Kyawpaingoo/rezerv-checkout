namespace Application.Payments;

// The notification's signature failed or its payload could not be read. Returned as HTTP 400:
// it can't be shown to come from the provider, so nothing in it is trusted.
public class PaymentNotificationException(string message, Exception? innerException = null)
    : Exception(message, innerException);
