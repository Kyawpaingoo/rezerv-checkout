using System.Text.Json;
using Application.Abstractions.IServices;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Infra.Redis;

// Redis cache; errors are treated as cache misses.
internal sealed class RedisCacheService : ICacheService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisCacheService> _logger;

    public RedisCacheService(IConnectionMultiplexer redis, ILogger<RedisCacheService> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    // Reads a JSON value, or null on miss or error.
    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken) where T : class
    {
        try
        {
            var value = await _redis.GetDatabase().StringGetAsync(key).WaitAsync(cancellationToken);
            return value.IsNullOrEmpty ? null : JsonSerializer.Deserialize<T>(value.ToString(), JsonOptions);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            _logger.LogWarning(ex, "Redis unavailable, cache miss for {CacheKey}", key);
            return null;
        }
        catch (JsonException ex)
        {
            // Unreadable (e.g. old format): treat as a miss.
            _logger.LogWarning(ex, "Cached value for {CacheKey} could not be read, cache miss", key);
            return null;
        }
    }

    // Writes a JSON value with a TTL.
    public async Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken) where T : class
    {
        try
        {
            var json = JsonSerializer.Serialize(value, JsonOptions);
            await _redis.GetDatabase().StringSetAsync(key, json, ttl).WaitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            _logger.LogWarning(ex, "Redis unavailable, value not cached for {CacheKey}", key);
        }
    }

    // Deletes a key.
    public async Task RemoveAsync(string key, CancellationToken ct)
    {
        try
        {
            await _redis.GetDatabase().KeyDeleteAsync(key).WaitAsync(ct);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            _logger.LogWarning(ex, "Redis unavailable, could not remove {CacheKey}; it expires on its own", key);
        }
    }
}
