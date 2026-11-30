using Domain.Entities;

namespace Application.Abstractions.IRepository;

public interface ICustomerCardRepository
{
    // Returns false when the customer already has this token (unique index), so a repeated
    // notification never saves the same card twice.
    Task<bool> InsertAsync(CustomerCard card, CancellationToken ct);

    // The id of the customer's card with this token, or null. Used when InsertAsync returned false, to
    // find the card that an earlier notification (or an earlier payment with the same card) saved.
    Task<int?> GetIdByTokenAsync(int customerId, string customerToken, CancellationToken ct);

    Task<IReadOnlyList<CustomerCard>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken);

    // Returns null when the card does not exist or belongs to another customer. Always reads MySQL,
    // never the cards cache: checkout uses it for the ownership check and sends its token to 2C2P.
    Task<CustomerCard?> GetForCustomerAsync(int cardId, int customerId, CancellationToken cancellationToken);
}
