namespace Application.Abstractions.IServices;

public interface ICacheService
{
    // Returns null on a cache miss.
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken) where T : class;

    Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken) where T : class;

    // A Redis failure is logged, not thrown: the entry's TTL is the backstop.
    Task RemoveAsync(string key, CancellationToken ct);
}
