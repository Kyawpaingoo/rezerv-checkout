namespace Application.Abstractions.IServices;

public interface IDistributedLock
{
    // Returns null when another request holds the lock. Dispose the result to release the lock.
    Task<IAsyncDisposable?> AcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken);
}
