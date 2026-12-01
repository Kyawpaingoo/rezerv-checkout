namespace Application.Payments;

// Provider unreachable or returned an unreadable or unverified response.
public class PaymentGatewayException(string message, Exception? innerException = null)
    : Exception(message, innerException);
