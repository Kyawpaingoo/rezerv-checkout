using Application.CustomerCards;

namespace Application.Abstractions.IServices;

public interface ICustomerCardService
{
    // Returns null when the customer does not exist, and an empty list when they have no saved cards.
    Task<IReadOnlyList<CustomerCardResponse>?> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken);
}
