using Application.Abstractions;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infra.Persistence.Repositories;

internal sealed class CustomerCardRepository(CheckoutDbContext db) : ICustomerCardRepository
{
    // Newest card first, so the most recently saved card is the first option in the dropdown.
    public async Task<IReadOnlyList<CustomerCard>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken)
    {
        return await db.CustomerCards
            .AsNoTracking()
            .Where(c => c.CustomerId == customerId)
            .OrderByDescending(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    // Filtering on both ids is the ownership check. Another customer's card gives the same null as a
    // missing card, so checkout cannot reveal which card ids exist for other customers.
    public async Task<CustomerCard?> GetForCustomerAsync(int cardId, int customerId, CancellationToken cancellationToken)
    {
        return await db.CustomerCards
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == cardId && c.CustomerId == customerId, cancellationToken);
    }
}
