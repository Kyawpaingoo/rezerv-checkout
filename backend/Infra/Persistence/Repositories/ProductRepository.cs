using Application.Abstractions.IRepository;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infra.Persistence.Repositories;

// EF Core repository for products.
internal sealed class ProductRepository : IProductRepository
{
    private readonly CheckoutDbContext _dbContext;

    public ProductRepository(CheckoutDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // Lists all products by id.
    public async Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _dbContext.Products
            .AsNoTracking()
            .OrderBy(p => p.Id)
            .ToListAsync(cancellationToken);
    }

    // Gets a product by id, or null.
    public async Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return await _dbContext.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }
}
