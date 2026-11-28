using Application.Abstractions;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Infra.Redis;

internal sealed class RedisDistributedLock(IConnectionMultiplexer redis, ILogger<RedisDistributedLock> logger)
    : IDistributedLock
{
    // Deletes the key only if it still holds our token. If our lock expired and another request
    // took it, a plain DEL would remove their lock; this script leaves it alone.
    private const string ReleaseScript =
        "if redis.call('GET', KEYS[1]) == ARGV[1] then return redis.call('DEL', KEYS[1]) else return 0 end";

    public async Task<IAsyncDisposable?> TryAcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken)
    {
        var ownerToken = Guid.NewGuid().ToString("N");

        try
        {
            // SET key token NX PX ttl: only succeeds when nobody holds the key.
            var acquired = await redis.GetDatabase()
                .StringSetAsync(key, ownerToken, ttl, When.NotExists)
                .WaitAsync(cancellationToken);

            return acquired ? new RedisLockHandle(redis, logger, key, ownerToken) : null;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            // Redis down must not block payments: carry on without the lock.
            // The unique index on transaction.idempotency_key still stops a second transaction.
            logger.LogWarning(ex, "Redis unavailable, continuing without lock {LockKey}", key);
            return new NoLockHandle();
        }
    }

    private sealed class RedisLockHandle(
        IConnectionMultiplexer redis, ILogger logger, string key, string ownerToken) : IAsyncDisposable
    {
        // No cancellation token on purpose: the lock must be released even if the request was cancelled.
        public async ValueTask DisposeAsync()
        {
            try
            {
                await redis.GetDatabase().ScriptEvaluateAsync(ReleaseScript, [key], [ownerToken]);
            }
            catch (Exception ex) when (ex is RedisException or TimeoutException)
            {
                // Not fatal: the TTL frees the key.
                logger.LogWarning(ex, "Could not release lock {LockKey}; it expires on its own", key);
            }
        }
    }

    private sealed class NoLockHandle : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
