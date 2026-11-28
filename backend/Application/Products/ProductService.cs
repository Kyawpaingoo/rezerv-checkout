using Application.Abstractions;

namespace Application.Products;

public class ProductService(IProductRepository productRepository)
{
    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var products = await productRepository.GetAllAsync(cancellationToken);
        return products.Select(ProductResponse.From).ToList();
    }

    public async Task<ProductResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var product = await productRepository.GetByIdAsync(id, cancellationToken);
        return product is null ? null : ProductResponse.From(product);
    }
}
