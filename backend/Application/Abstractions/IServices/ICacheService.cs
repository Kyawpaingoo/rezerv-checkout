namespace Application.Abstractions.IServices;

// Simple key-value cache.
public interface ICacheService
{
    // Gets a cached value, or null on a miss.
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken) where T : class;

    // Stores a value with a time-to-live.
    Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken) where T : class;

    // Removes a cached value; failures are logged, not thrown.
    Task RemoveAsync(string key, CancellationToken ct);
}
