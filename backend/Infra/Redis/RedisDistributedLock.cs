using Application.Abstractions.IServices;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Infra.Redis;

internal sealed class RedisDistributedLock : IDistributedLock
{
    // Deletes the key only if it still holds our token. If our lock expired and another request
    // took it, a plain DEL would remove their lock; this script leaves it alone.
    private const string ReleaseScript =
        "if redis.call('GET', KEYS[1]) == ARGV[1] then return redis.call('DEL', KEYS[1]) else return 0 end";

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisDistributedLock> _logger;

    public RedisDistributedLock(IConnectionMultiplexer redis, ILogger<RedisDistributedLock> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    public async Task<IAsyncDisposable?> AcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken)
    {
        var ownerToken = Guid.NewGuid().ToString("N");

        try
        {
            // SET key token NX PX ttl: only succeeds when nobody holds the key.
            var acquired = await _redis.GetDatabase()
                .StringSetAsync(key, ownerToken, ttl, When.NotExists)
                .WaitAsync(cancellationToken);

            return acquired ? new RedisLockHandle(_redis, _logger, key, ownerToken) : null;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            // Redis down must not block payments: carry on without the lock.
            // The unique index on transaction.idempotency_key still stops a second transaction.
            _logger.LogWarning(ex, "Redis unavailable, continuing without lock {LockKey}", key);
            return new NoLockHandle();
        }
    }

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

        // No cancellation token on purpose: the lock must be released even if the request was cancelled.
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

    private sealed class NoLockHandle : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
