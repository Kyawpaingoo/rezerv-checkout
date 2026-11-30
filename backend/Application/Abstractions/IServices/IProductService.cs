using Application.Products;

namespace Application.Abstractions.IServices;

public interface IProductService
{
    Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken);

    // Returns null when the product does not exist.
    Task<ProductResponse?> GetByIdAsync(int id, CancellationToken cancellationToken);
}
