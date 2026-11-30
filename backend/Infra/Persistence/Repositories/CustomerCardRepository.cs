using Application.Abstractions.IRepository;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infra.Persistence.Repositories;

internal sealed class CustomerCardRepository : ICustomerCardRepository
{
    private readonly CheckoutDbContext _dbContext;

    public CustomerCardRepository(CheckoutDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    private const string CustomerTokenIndex = "ux_customer_card_customer_token";

    // Insert-and-catch rather than check-then-insert: two parallel notifications could both see
    // "no card" and both insert. The unique index decides atomically.
    public async Task<bool> InsertAsync(CustomerCard card, CancellationToken ct)
    {
        _dbContext.CustomerCards.Add(card);

        try
        {
            await _dbContext.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (MySqlErrors.IsDuplicateKey(ex, CustomerTokenIndex))
        {
            // Stop tracking the rejected row, or a later SaveChangesAsync in this request would retry the insert.
            _dbContext.Entry(card).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<int?> GetIdByTokenAsync(int customerId, string customerToken, CancellationToken ct)
    {
        return await _dbContext.CustomerCards
            .AsNoTracking()
            .Where(c => c.CustomerId == customerId && c.CustomerToken == customerToken)
            .Select(c => (int?)c.Id)
            .SingleOrDefaultAsync(ct);
    }

    // Newest card first, so the most recently saved card is the first option in the dropdown.
    public async Task<IReadOnlyList<CustomerCard>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken)
    {
        return await _dbContext.CustomerCards
            .AsNoTracking()
            .Where(c => c.CustomerId == customerId)
            .OrderByDescending(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    // Filtering on both ids is the ownership check. Another customer's card gives the same null as a
    // missing card, so checkout cannot reveal which card ids exist for other customers.
    public async Task<CustomerCard?> GetForCustomerAsync(int cardId, int customerId, CancellationToken cancellationToken)
    {
        return await _dbContext.CustomerCards
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == cardId && c.CustomerId == customerId, cancellationToken);
    }
}
