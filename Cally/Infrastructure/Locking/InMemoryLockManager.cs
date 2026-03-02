using System.Collections.Concurrent;
using Cally.Application.Contracts.Infrastructure;

namespace Cally.Infrastructure.Locking;

/// <summary>
/// In-memory lock manager for single-instance deployments.
/// Uses SemaphoreSlim.
/// </summary>
internal sealed class InMemoryLockManager : ILockManager, IDisposable
{
    private readonly ConcurrentDictionary<string, LockEntry> _locks = new();
    private readonly Timer _cleanupTimer;
    private bool _disposed;

    public InMemoryLockManager()
        => _cleanupTimer = new Timer
        (
            _ => CleanupExpiredLocks(),
            null,
            TimeSpan.FromSeconds(30),
            TimeSpan.FromSeconds(30)
        );

    /// <inheritdoc />
    public async Task<ICallyLock?> TryAcquireAsync(string key, TimeSpan expiry, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var entry = _locks.GetOrAdd(key, _ => new LockEntry());

        if (await entry.Semaphore.WaitAsync(TimeSpan.Zero, ct))
        {
            entry.ExpiresAt = DateTimeOffset.UtcNow.Add(expiry);
            entry.HolderId = Guid.NewGuid().ToString();

            return new InMemoryLockHandle(key, entry.HolderId, entry, this);
        }

        if (entry.ExpiresAt < DateTimeOffset.UtcNow)
        {
            if (await entry.Semaphore.WaitAsync(TimeSpan.Zero, ct))
            {
                entry.ExpiresAt = DateTimeOffset.UtcNow.Add(expiry);
                entry.HolderId = Guid.NewGuid().ToString();

                return new InMemoryLockHandle(key, entry.HolderId, entry, this);
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<ICallyLock> AcquireAsync(string key, TimeSpan expiry, TimeSpan timeout,
        CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var deadline = DateTimeOffset.UtcNow.Add(timeout);
        var retryDelay = TimeSpan.FromMilliseconds(50);

        while (DateTimeOffset.UtcNow < deadline)
        {
            var handle = await TryAcquireAsync(key, expiry, ct);
            if (handle is not null)
            {
                return handle;
            }

            await Task.Delay(retryDelay, ct);

            if (retryDelay < TimeSpan.FromMilliseconds(500))
            {
                retryDelay = TimeSpan.FromMilliseconds(retryDelay.TotalMilliseconds * 1.5);
            }
        }

        throw new TimeoutException($"Failed to acquire lock for key '{key}' within {timeout}.");
    }

    private void Release(string key, string holderId)
    {
        if (!_locks.TryGetValue(key, out var entry))
            return;

        if (entry.HolderId != holderId)
            return;

        entry.HolderId = null;
        entry.ExpiresAt = DateTimeOffset.MinValue;

        try
        {
            entry.Semaphore.Release();
        }
        catch (SemaphoreFullException)
        {
        }
    }

    private bool Extend(string key, string holderId, TimeSpan expiry)
    {
        if (!_locks.TryGetValue(key, out var entry))
            return false;
        if (entry.HolderId != holderId)
            return false;

        entry.ExpiresAt = DateTimeOffset.UtcNow.Add(expiry);

        return true;
    }

    private void CleanupExpiredLocks()
    {
        if (_disposed)
            return;

        var now = DateTimeOffset.UtcNow;
        var expiredKeys = _locks
            .Where(kvp => kvp.Value.ExpiresAt < now && kvp.Value.HolderId is not null)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var key in expiredKeys)
        {
            if (!_locks.TryGetValue(key, out var entry))
                continue;

            if (entry.ExpiresAt >= now || entry.HolderId is null)
                continue;

            entry.HolderId = null;

            try
            {
                entry.Semaphore.Release();
            }
            catch (SemaphoreFullException)
            {
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) 
            return;
        
        _disposed = true;

        _cleanupTimer.Dispose();

        foreach (var entry in _locks.Values)
            entry.Semaphore.Dispose();

        _locks.Clear();
    }

    private sealed class LockEntry
    {
        public SemaphoreSlim Semaphore { get; } = new(1, 1);
        public DateTimeOffset ExpiresAt { get; set; } = DateTimeOffset.MinValue;
        public string? HolderId { get; set; }
    }

    private sealed class InMemoryLockHandle(string key, string holderId, LockEntry entry, InMemoryLockManager manager)
        : ICallyLock
    {
        private bool _disposed;

        /// <inheritdoc />
        public string Key { get; } = key;

        /// <inheritdoc />
        public bool IsHeld => !_disposed && entry.HolderId == holderId;

        /// <inheritdoc />
        public Task<bool> ExtendAsync(TimeSpan expiry, CancellationToken ct = default)
        => Task.FromResult(!_disposed && manager.Extend(Key, holderId, expiry));

        /// <inheritdoc />
        public ValueTask DisposeAsync()
        {
            if (_disposed) 
                return ValueTask.CompletedTask;
            
            _disposed = true;

            manager.Release(Key, holderId);

            return ValueTask.CompletedTask;
        }
    }
}