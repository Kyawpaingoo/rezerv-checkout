using Application.Abstractions;

namespace Application.Products;

public class ProductService(IProductRepository productRepository, ICacheService cache)
{
    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var cached = await cache.GetAsync<IReadOnlyList<ProductResponse>>(LookupCache.AllProductsKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var products = await productRepository.GetAllAsync(cancellationToken);
        var response = products.Select(ProductResponse.From).ToList();

        await cache.SetAsync(LookupCache.AllProductsKey, response, LookupCache.LookupDuration, cancellationToken);
        return response;
    }

    public async Task<ProductResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var cacheKey = LookupCache.ProductKey(id);
        var cached = await cache.GetAsync<ProductResponse>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var product = await productRepository.GetByIdAsync(id, cancellationToken);
        if (product is null)
        {
            return null;
        }

        var response = ProductResponse.From(product);
        await cache.SetAsync(cacheKey, response, LookupCache.LookupDuration, cancellationToken);
        return response;
    }
}
