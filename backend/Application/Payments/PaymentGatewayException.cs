namespace Application.Payments;

// The provider could not be reached, timed out, or sent a response we cannot read or whose
// signature fails. A normal decline is not an exception: it is a result with IsSuccess = false.
public class PaymentGatewayException(string message, Exception? innerException = null)
    : Exception(message, innerException);
