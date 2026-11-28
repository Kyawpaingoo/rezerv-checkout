namespace Application.Abstractions;

public interface IDistributedLock
{
    // Returns null when another request holds the lock. Dispose the result to release the lock.
    Task<IAsyncDisposable?> TryAcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken);
}
