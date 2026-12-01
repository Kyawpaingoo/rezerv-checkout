namespace Application.Payments;

// Notification could not be verified or read (HTTP 400).
public class PaymentNotificationException(string message, Exception? innerException = null)
    : Exception(message, innerException);
