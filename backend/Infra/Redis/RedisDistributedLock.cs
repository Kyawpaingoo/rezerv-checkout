using Application.Abstractions.IServices;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Infra.Redis;

// Distributed lock backed by Redis.
internal sealed class RedisDistributedLock : IDistributedLock
{
    // Deletes the key only if we still own it.
    private const string ReleaseScript =
        "if redis.call('GET', KEYS[1]) == ARGV[1] then return redis.call('DEL', KEYS[1]) else return 0 end";

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisDistributedLock> _logger;

    public RedisDistributedLock(IConnectionMultiplexer redis, ILogger<RedisDistributedLock> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    // Tries to take the lock; null if someone else holds it.
    public async Task<IAsyncDisposable?> AcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken)
    {
        var ownerToken = Guid.NewGuid().ToString("N");

        try
        {
            // SET NX: succeeds only if nobody holds the key.
            var acquired = await _redis.GetDatabase()
                .StringSetAsync(key, ownerToken, ttl, When.NotExists)
                .WaitAsync(cancellationToken);

            return acquired ? new RedisLockHandle(_redis, _logger, key, ownerToken) : null;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            // Redis down: continue without a lock; the DB unique index still protects us.
            _logger.LogWarning(ex, "Redis unavailable, continuing without lock {LockKey}", key);
            return new NoLockHandle();
        }
    }

    // Releases a held Redis lock on dispose.
    private sealed class RedisLockHandle : IAsyncDisposable
    {
        private readonly IConnectionMultiplexer _redis;
        private readonly ILogger _logger;
        private readonly string _key;
        private readonly string _ownerToken;

        public RedisLockHandle(IConnectionMultiplexer redis, ILogger logger, string key, string ownerToken)
        {
            _redis = redis;
            _logger = logger;
            _key = key;
            _ownerToken = ownerToken;
        }

        // Releases the lock, even if the request was cancelled.
        public async ValueTask DisposeAsync()
        {
            try
            {
                await _redis.GetDatabase().ScriptEvaluateAsync(ReleaseScript, [_key], [_ownerToken]);
            }
            catch (Exception ex) when (ex is RedisException or TimeoutException)
            {
                // Not fatal: the TTL frees the key.
                _logger.LogWarning(ex, "Could not release lock {LockKey}; it expires on its own", _key);
            }
        }
    }

    // Placeholder handle used when Redis is down.
    private sealed class NoLockHandle : IAsyncDisposable
    {
        // Nothing to release.
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
