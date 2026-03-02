using Cally.Application.Contracts.Application;
using Cally.Application.Contracts.Infrastructure;

namespace Cally.Infrastructure.Locking;

/// <summary>
/// Redis-based distributed lock manager for multi-instance deployments.
/// Uses Redis SET NX with expiration for lock acquisition.
/// </summary>
internal sealed class RedisLockManager(IRedisClient client, string lockPrefix = "cally:lock") : ILockManager
{
    private readonly IRedisClient _client = client ?? throw new ArgumentNullException(nameof(client));

    /// <inheritdoc />
    public async Task<ICallyLock?> TryAcquireAsync(string key, TimeSpan expiry, CancellationToken ct = default)
    {
        var lockKey = BuildLockKey(key);
        var lockValue = Guid.NewGuid().ToString();

        var acquired = await _client.LockAcquireAsync(lockKey, lockValue, expiry, ct);

        return acquired ? new RedisLockHandle(key, lockKey, lockValue, _client) : null;
    }

    /// <inheritdoc />
    public async Task<ICallyLock> AcquireAsync(string key, TimeSpan expiry, TimeSpan timeout, CancellationToken ct = default)
    {
        var deadline = DateTimeOffset.UtcNow.Add(timeout);
        var retryDelay = TimeSpan.FromMilliseconds(50);

        while (DateTimeOffset.UtcNow < deadline)
        {
            var handle = await TryAcquireAsync(key, expiry, ct);
            
            if (handle is not null)
                return handle;

            await Task.Delay(retryDelay, ct);

            if (retryDelay < TimeSpan.FromMilliseconds(500))
            {
                retryDelay = TimeSpan.FromMilliseconds(retryDelay.TotalMilliseconds * 1.5);
            }
        }

        throw new TimeoutException($"Failed to acquire lock for key '{key}' within {timeout}.");
    }

    private string BuildLockKey(string key) => $"{lockPrefix}:{key}";

    private sealed class RedisLockHandle(string key, string lockKey, string lockValue, IRedisClient client)
        : ICallyLock
    {
        private bool _disposed;
        private bool _isHeld = true;

        /// <inheritdoc />
        public string Key { get; } = key;

        /// <inheritdoc />
        public bool IsHeld => !_disposed && _isHeld;

        /// <inheritdoc />
        public async Task<bool> ExtendAsync(TimeSpan expiry, CancellationToken ct = default)
        {
            if (_disposed || !_isHeld) 
                return false;

            var extended = await client.LockExtendAsync(lockKey, lockValue, expiry, ct);

            if (!extended)
                _isHeld = false;

            return extended;
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            if (_disposed) 
                return;
            
            _disposed = true;

            if (_isHeld)
            {
                await client.LockReleaseAsync(lockKey, lockValue, CancellationToken.None);
                
                _isHeld = false;
            }
        }
    }
}
