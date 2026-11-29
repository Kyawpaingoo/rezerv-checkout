using System.Text.Json;
using Application.Abstractions;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Infra.Redis;

// Cache failures never fail a request: a Redis error counts as a miss and the caller reads MySQL.
internal sealed class RedisCacheService(IConnectionMultiplexer redis, ILogger<RedisCacheService> logger)
    : ICacheService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken) where T : class
    {
        try
        {
            var value = await redis.GetDatabase().StringGetAsync(key).WaitAsync(cancellationToken);
            return value.IsNullOrEmpty ? null : JsonSerializer.Deserialize<T>(value.ToString(), JsonOptions);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning(ex, "Redis unavailable, cache miss for {CacheKey}", key);
            return null;
        }
        catch (JsonException ex)
        {
            // E.g. written by an older version of the response before a field was added: reload it.
            logger.LogWarning(ex, "Cached value for {CacheKey} could not be read, cache miss", key);
            return null;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken) where T : class
    {
        try
        {
            var json = JsonSerializer.Serialize(value, JsonOptions);
            await redis.GetDatabase().StringSetAsync(key, json, ttl).WaitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning(ex, "Redis unavailable, value not cached for {CacheKey}", key);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken ct)
    {
        try
        {
            await redis.GetDatabase().KeyDeleteAsync(key).WaitAsync(ct);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning(ex, "Redis unavailable, could not remove {CacheKey}; it expires on its own", key);
        }
    }
}
