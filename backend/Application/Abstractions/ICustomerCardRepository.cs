using Domain.Entities;

namespace Application.Abstractions;

public interface ICustomerCardRepository
{
    Task<IReadOnlyList<CustomerCard>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken);

    // Returns null when the card does not exist or belongs to another customer. Always reads MySQL,
    // never the cards cache: checkout uses it for the ownership check and sends its token to 2C2P.
    Task<CustomerCard?> GetForCustomerAsync(int cardId, int customerId, CancellationToken cancellationToken);
}
