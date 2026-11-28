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
}
