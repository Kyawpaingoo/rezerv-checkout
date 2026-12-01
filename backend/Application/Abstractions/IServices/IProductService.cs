using Application.Products;

namespace Application.Abstractions.IServices;

// Reads products.
public interface IProductService
{
    // Lists all products.
    Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken);

    // Gets a product by id, or null.
    Task<ProductResponse?> GetByIdAsync(int id, CancellationToken cancellationToken);
}
