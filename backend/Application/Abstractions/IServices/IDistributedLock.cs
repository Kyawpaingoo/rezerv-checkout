namespace Application.Abstractions.IServices;

// Lock shared across app instances.
public interface IDistributedLock
{
    // Acquires a lock, or returns null if it is held; dispose to release.
    Task<IAsyncDisposable?> AcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken);
}
