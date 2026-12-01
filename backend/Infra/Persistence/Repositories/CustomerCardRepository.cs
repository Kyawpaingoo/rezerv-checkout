using Application.Abstractions.IRepository;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infra.Persistence.Repositories;

// EF Core repository for saved cards.
internal sealed class CustomerCardRepository : ICustomerCardRepository
{
    private readonly CheckoutDbContext _dbContext;

    public CustomerCardRepository(CheckoutDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    private const string CustomerTokenIndex = "ux_customer_card_customer_token";

    // Inserts a card; returns false if it already exists (unique index).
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
            // Stop tracking the rejected row.
            _dbContext.Entry(card).State = EntityState.Detached;
            return false;
        }
    }

    // Finds a card id by customer and token.
    public async Task<int?> GetIdByTokenAsync(int customerId, string customerToken, CancellationToken ct)
    {
        return await _dbContext.CustomerCards
            .AsNoTracking()
            .Where(c => c.CustomerId == customerId && c.CustomerToken == customerToken)
            .Select(c => (int?)c.Id)
            .SingleOrDefaultAsync(ct);
    }

    // Lists a customer's cards, newest first.
    public async Task<IReadOnlyList<CustomerCard>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken)
    {
        return await _dbContext.CustomerCards
            .AsNoTracking()
            .Where(c => c.CustomerId == customerId)
            .OrderByDescending(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    // Gets a card only if it belongs to the customer.
    public async Task<CustomerCard?> GetForCustomerAsync(int cardId, int customerId, CancellationToken cancellationToken)
    {
        return await _dbContext.CustomerCards
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == cardId && c.CustomerId == customerId, cancellationToken);
    }
}
