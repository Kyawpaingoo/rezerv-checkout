using Domain.Entities;

namespace Application.Abstractions.IRepository;

// Data access for saved customer cards.
public interface ICustomerCardRepository
{
    // Saves a card; returns false if the customer already has this token.
    Task<bool> InsertAsync(CustomerCard card, CancellationToken ct);

    // Finds the id of the customer's card with this token, or null.
    Task<int?> GetIdByTokenAsync(int customerId, string customerToken, CancellationToken ct);

    // Lists a customer's saved cards.
    Task<IReadOnlyList<CustomerCard>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken);

    // Gets a card only if it belongs to the customer; reads MySQL, not the cache.
    Task<CustomerCard?> GetForCustomerAsync(int cardId, int customerId, CancellationToken cancellationToken);
}
