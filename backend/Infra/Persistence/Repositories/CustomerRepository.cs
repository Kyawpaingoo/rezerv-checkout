using Application.Abstractions.IRepository;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infra.Persistence.Repositories;

// EF Core repository for customers.
internal sealed class CustomerRepository : ICustomerRepository
{
    private readonly CheckoutDbContext _dbContext;

    public CustomerRepository(CheckoutDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // Lists all customers by id.
    public async Task<IReadOnlyList<Customer>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _dbContext.Customers
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    // Gets a customer by id, or null.
    public async Task<Customer?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return await _dbContext.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }
}
