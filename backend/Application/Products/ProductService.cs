using Application.Abstractions.IRepository;
using Application.Abstractions.IServices;

namespace Application.Products;

// Reads products, cached in Redis.
public class ProductService : IProductService
{
    private readonly IProductRepository _productRepository;
    private readonly ICacheService _cache;

    public ProductService(
        IProductRepository productRepository,
        ICacheService cache)
    {
        _productRepository = productRepository;
        _cache = cache;
    }

    // Lists all products.
    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var cached = await _cache.GetAsync<IReadOnlyList<ProductResponse>>(LookupCache.AllProductsKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var products = await _productRepository.GetAllAsync(cancellationToken);
        var response = products.Select(ProductResponse.From).ToList();

        await _cache.SetAsync(LookupCache.AllProductsKey, response, LookupCache.LookupDuration, cancellationToken);
        return response;
    }

    // Gets a product by id, or null.
    public async Task<ProductResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var cacheKey = LookupCache.ProductKey(id);
        var cached = await _cache.GetAsync<ProductResponse>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var product = await _productRepository.GetByIdAsync(id, cancellationToken);
        if (product is null)
        {
            return null;
        }

        var response = ProductResponse.From(product);
        await _cache.SetAsync(cacheKey, response, LookupCache.LookupDuration, cancellationToken);
        return response;
    }
}
