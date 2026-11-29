namespace Application.Payments;

// How the provider says a payment ended. Pending is a real answer, not a failure: the bank may still
// be processing, and marking it Failed would block the Succeeded that arrives later.
public enum PaymentOutcome
{
    Succeeded,
    Failed,
    Pending
}
