using Application.CustomerCards;

namespace Application.Abstractions.IServices;

// Reads customers' saved cards.
public interface ICustomerCardService
{
    // Lists a customer's saved cards, or null if the customer does not exist.
    Task<IReadOnlyList<CustomerCardResponse>?> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken);
}
