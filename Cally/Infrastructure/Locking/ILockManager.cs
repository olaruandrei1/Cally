using Cally.Application.Contracts.Infrastructure;

namespace Cally.Infrastructure.Locking;

/// <summary>
/// Internal interface for lock manager implementations.
/// Used by both InMemoryLockManager and RedisLockManager.
/// </summary>
internal interface ILockManager
{
    /// <summary>
    /// Attempts to acquire a lock for the specified key.
    /// </summary>
    Task<ICallyLock?> TryAcquireAsync(string key, TimeSpan expiry, CancellationToken ct = default);

    /// <summary>
    /// Waits to acquire a lock for the specified key.
    /// </summary>
    Task<ICallyLock> AcquireAsync(string key, TimeSpan expiry, TimeSpan timeout, CancellationToken ct = default);
}