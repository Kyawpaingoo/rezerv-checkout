namespace Application.Payments;

public enum PaymentSessionMode
{
    // OneTime product with a new payment method: hosted page shows every method.
    AnyMethod,

    // Recurring product with a new payment method: hosted page shows cards only, with the save-card option.
    CardWithSaveOption,

    // Pay with a card the customer saved before: no hosted page.
    SavedCard
}
