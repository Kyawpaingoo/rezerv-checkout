using Domain.Entities;

namespace Application.Abstractions.IRepository;

// Data access for products.
public interface IProductRepository
{
    // Lists all products.
    Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken);

    // Gets a product by id, or null.
    Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken);
}
