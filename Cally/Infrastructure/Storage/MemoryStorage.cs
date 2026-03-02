using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Cally.Application.Contracts.Application;
using Cally.Domain.DTOs;
using Cally.Domain.Enums;

namespace Cally.Infrastructure.Storage;

/// <summary>
/// In-memory implementation of ICallyStorage.
/// Uses ConcurrentDictionary for thread-safe operations.
/// </summary>
public sealed class MemoryStorage : ICallyStorage, IDisposable
{
    private readonly ConcurrentDictionary<string, MemoryStorageEntry> _cache = new();
    private readonly ConcurrentDictionary<string, HashSet<string>> _tags = new();
    private readonly object _tagLock = new();
    private readonly long? _maxSizeBytes;
    private readonly EvictionPolicy _evictionPolicy;
    private readonly Timer _cleanupTimer;

    private long _currentSizeBytes;
    private bool _disposed;

    /// <inheritdoc />
    public CallyStorageStatus Status => CallyStorageStatus.Connected;

    /// <summary>
    /// Creates a new MemoryStorage instance.
    /// </summary>
    /// <param name="maxSizeBytes">Maximum memory size in bytes. Null for unlimited.</param>
    /// <param name="evictionPolicy">Policy for evicting entries when full.</param>
    /// <param name="cleanupIntervalSeconds">Interval for cleanup of expired entries.</param>
    public MemoryStorage(
        long? maxSizeBytes = null,
        EvictionPolicy evictionPolicy = EvictionPolicy.LeastRecentlyUsed,
        int cleanupIntervalSeconds = 60
    )
    {
        _maxSizeBytes = maxSizeBytes;
        _evictionPolicy = evictionPolicy;
        _cleanupTimer = new Timer(
            _ => CleanupExpired(),
            null,
            TimeSpan.FromSeconds(cleanupIntervalSeconds),
            TimeSpan.FromSeconds(cleanupIntervalSeconds)
        );
    }

    #region Connection

    /// <inheritdoc />
    public Task<bool> IsAvailableAsync(CancellationToken ct = default)
    => Task.FromResult(!_disposed);

    /// <inheritdoc />
    public Task ConnectAsync(CancellationToken ct = default)
    => Task.CompletedTask;


    /// <inheritdoc />
    public Task DisconnectAsync(CancellationToken ct = default)
    => Task.CompletedTask;

    #endregion

    #region Basic Operations

    /// <inheritdoc />
    public Task<byte[]?> GetAsync(string key, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(key, out var entry))
        {
            if (entry.IsExpired)
            {
                TryRemoveEntry(key, entry);
                return Task.FromResult<byte[]?>(null);
            }

            entry.LastAccessedAt = DateTimeOffset.UtcNow;
            entry.AccessCount++;
            
            return Task.FromResult<byte[]?>(entry.Value);
        }

        return Task.FromResult<byte[]?>(null);
    }

    /// <inheritdoc />
    public Task SetAsync(string key, byte[] value, TimeSpan? expiration = null, CancellationToken ct = default)
    {
        var entry = new MemoryStorageEntry
        {
            Key = key,
            Value = value,
            CreatedAt = DateTimeOffset.UtcNow,
            LastAccessedAt = DateTimeOffset.UtcNow,
            ExpiresAt = expiration.HasValue ? DateTimeOffset.UtcNow.Add(expiration.Value) : null,
            SlidingExpiration = null,
            AccessCount = 0
        };

        SetEntry(key, entry);
        
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> SetIfNotExistsAsync(string key, byte[] value, TimeSpan? expiration = null, CancellationToken ct = default)
    {
        var entry = new MemoryStorageEntry
        {
            Key = key,
            Value = value,
            CreatedAt = DateTimeOffset.UtcNow,
            LastAccessedAt = DateTimeOffset.UtcNow,
            ExpiresAt = expiration.HasValue ? DateTimeOffset.UtcNow.Add(expiration.Value) : null,
            SlidingExpiration = null,
            AccessCount = 0
        };

        var added = _cache.TryAdd(key, entry);
        
        if (added)
        {
            Interlocked.Add(ref _currentSizeBytes, value.Length);
        }

        return Task.FromResult(added);
    }

    /// <inheritdoc />
    public Task<bool> SetIfExistsAsync(string key, byte[] value, TimeSpan? expiration = null,
        CancellationToken ct = default)
    {
        if (_cache.TryGetValue(key, out var existingEntry))
        {
            var newEntry = new MemoryStorageEntry
            {
                Key = key,
                Value = value,
                CreatedAt = existingEntry.CreatedAt,
                LastAccessedAt = DateTimeOffset.UtcNow,
                ExpiresAt = expiration.HasValue ? DateTimeOffset.UtcNow.Add(expiration.Value) : null,
                SlidingExpiration = null,
                AccessCount = existingEntry.AccessCount
            };

            if (_cache.TryUpdate(key, newEntry, existingEntry))
            {
                Interlocked.Add(ref _currentSizeBytes, value.Length - existingEntry.Value.Length);
                
                return Task.FromResult(true);
            }
        }

        return Task.FromResult(false);
    }

    /// <inheritdoc />
    public Task<bool> RemoveAsync(string key, CancellationToken ct = default)
    {
        if (_cache.TryRemove(key, out var entry))
        {
            Interlocked.Add(ref _currentSizeBytes, -entry.Value.Length);
            
            RemoveKeyFromTags(key);
            
            return Task.FromResult(true);
        }

        return Task.FromResult(false);
    }

    /// <inheritdoc />
    public Task<bool> ExistsAsync(string key, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(key, out var entry))
        {
            if (entry.IsExpired)
            {
                TryRemoveEntry(key, entry);
                
                return Task.FromResult(false);
            }

            return Task.FromResult(true);
        }

        return Task.FromResult(false);
    }

    #endregion

    #region Batch Operations

    /// <inheritdoc />
    public Task<IDictionary<string, byte[]>> GetManyAsync(IEnumerable<string> keys, CancellationToken ct = default)
    {
        Dictionary<string, byte[]> result = new();

        foreach (var key in keys.Distinct())
        {
            if (!_cache.TryGetValue(key, out var entry) || entry.IsExpired)
                continue;

            entry.LastAccessedAt = DateTimeOffset.UtcNow;
            entry.AccessCount++;

            result[key] = entry.Value;
        }

        return Task.FromResult<IDictionary<string, byte[]>>(result);
    }

    /// <inheritdoc />
    public Task SetManyAsync(IDictionary<string, byte[]> items, TimeSpan? expiration = null,
        CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var expiresAt = expiration.HasValue ? now.Add(expiration.Value) : (DateTimeOffset?)null;

        foreach (var (key, value) in items)
        {
            var entry = new MemoryStorageEntry
            {
                Key = key,
                Value = value,
                CreatedAt = now,
                LastAccessedAt = now,
                ExpiresAt = expiresAt,
                SlidingExpiration = null,
                AccessCount = 0
            };

            SetEntry(key, entry);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<int> RemoveManyAsync(IEnumerable<string> keys, CancellationToken ct = default)
    {
        var removed = 0;

        foreach (var key in keys)
        {
            if (!_cache.TryRemove(key, out var entry))
                continue;

            Interlocked.Add(ref _currentSizeBytes, -entry.Value.Length);

            RemoveKeyFromTags(key);

            removed++;
        }

        return Task.FromResult(removed);
    }

    #endregion

    #region Expiration

    /// <inheritdoc />
    public Task<TimeSpan?> GetTimeToLiveAsync(string key, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(key, out var entry))
        {
            if (entry.ExpiresAt.HasValue)
            {
                var ttl = entry.ExpiresAt.Value - DateTimeOffset.UtcNow;

                return Task.FromResult<TimeSpan?>(ttl > TimeSpan.Zero ? ttl : TimeSpan.Zero);
            }
        }

        return Task.FromResult<TimeSpan?>(null);
    }

    /// <inheritdoc />
    public Task<bool> SetExpirationAsync(string key, TimeSpan expiration, CancellationToken ct = default)
    {
        if (!_cache.TryGetValue(key, out var entry))
            return Task.FromResult(false);

        entry.ExpiresAt = DateTimeOffset.UtcNow.Add(expiration);

        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task<bool> PersistAsync(string key, CancellationToken ct = default)
    {
        if (!_cache.TryGetValue(key, out var entry))
            return Task.FromResult(false);

        entry.ExpiresAt = null;
        entry.SlidingExpiration = null;

        return Task.FromResult(true);
    }

    #endregion

    #region Tags

    /// <inheritdoc />
    public Task AddTagsAsync(string key, IEnumerable<string> tags, CancellationToken ct = default)
    {
        lock (_tagLock)
        {
            foreach (var tag in tags)
            {
                if (!_tags.TryGetValue(tag, out var keys))
                {
                    keys = new HashSet<string>();
                    _tags[tag] = keys;
                }

                keys.Add(key);
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> GetKeysByTagAsync(string tag, CancellationToken ct = default)
    {
        lock (_tagLock)
        {
            if (_tags.TryGetValue(tag, out var keys))
            {
                return Task.FromResult<IReadOnlyList<string>>(keys.ToList());
            }
        }

        return Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
    }

    /// <inheritdoc />
    public async Task<int> InvalidateTagAsync(string tag, CancellationToken ct = default)
    {
        IReadOnlyList<string> keys;

        lock (_tagLock)
        {
            if (_tags.TryRemove(tag, out var tagKeys))
            {
                keys = tagKeys.ToList();
            }
            else
            {
                return 0;
            }
        }

        return await RemoveManyAsync(keys, ct);
    }

    #endregion

    #region Key Scanning

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> GetKeysAsync(string pattern, CancellationToken ct = default)
    {
        var regex = PatternToRegex(pattern);

        var matchingKeys = _cache.Keys
            .Where(k => regex.IsMatch(k))
            .ToList();

        return Task.FromResult<IReadOnlyList<string>>(matchingKeys);
    }

    /// <inheritdoc />
    public Task<long> GetKeyCountAsync(CancellationToken ct = default)
        => Task.FromResult((long)_cache.Count);

    #endregion

    #region Diagnostics

    /// <inheritdoc />
    public Task<CallyStorageInfo> GetInfoAsync(CancellationToken ct = default)
    {
        CallyStorageInfo info = new()
        {
            KeyCount = _cache.Count,
            MemoryUsedBytes = Interlocked.Read(ref _currentSizeBytes),
            MemoryMaxBytes = _maxSizeBytes,
            ProviderType = "InMemory",
            IsWritable = !_maxSizeBytes.HasValue || Interlocked.Read(ref _currentSizeBytes) < _maxSizeBytes.Value
        };

        return Task.FromResult(info);
    }

    /// <inheritdoc />
    public Task FlushAsync(CancellationToken ct = default)
    {
        _cache.Clear();
        _tags.Clear();

        Interlocked.Exchange(ref _currentSizeBytes, 0);

        return Task.CompletedTask;
    }

    #endregion

    #region Utilities

    private void SetEntry(string key, MemoryStorageEntry entry)
    {
        if (_maxSizeBytes.HasValue)
        {
            var newSize = Interlocked.Read(ref _currentSizeBytes) + entry.Value.Length;

            if (_cache.TryGetValue(key, out var existing))
            {
                newSize -= existing.Value.Length;
            }

            while (newSize > _maxSizeBytes.Value && _cache.Count > 0)
            {
                EvictOne();
                newSize = Interlocked.Read(ref _currentSizeBytes) + entry.Value.Length;
            }
        }

        if (_cache.TryGetValue(key, out var existingEntry))
        {
            Interlocked.Add(ref _currentSizeBytes, -existingEntry.Value.Length);
        }

        _cache[key] = entry;

        Interlocked.Add(ref _currentSizeBytes, entry.Value.Length);
    }

    private void EvictOne()
    {
        KeyValuePair<string, MemoryStorageEntry>? toEvict = _evictionPolicy switch
        {
            EvictionPolicy.LeastRecentlyUsed => _cache.MinBy(x => x.Value.LastAccessedAt),
            EvictionPolicy.LeastFrequentlyUsed => _cache.MinBy(x => x.Value.AccessCount),
            EvictionPolicy.TimeToLive => _cache
                .Where(x => x.Value.ExpiresAt.HasValue)
                .MinBy(x => x.Value.ExpiresAt),
            EvictionPolicy.Random => _cache.FirstOrDefault(),
            _ => _cache.MinBy(x => x.Value.LastAccessedAt)
        };

        if (toEvict.HasValue)
        {
            TryRemoveEntry(toEvict.Value.Key, toEvict.Value.Value);
        }
    }

    private void TryRemoveEntry(string key, MemoryStorageEntry entry)
    {
        if (!_cache.TryRemove(key, out var removed))
            return;

        Interlocked.Add(ref _currentSizeBytes, -removed.Value.Length);

        RemoveKeyFromTags(key);
    }

    private void RemoveKeyFromTags(string key)
    {
        lock (_tagLock)
        {
            foreach (var tagSet in _tags.Values)
            {
                tagSet.Remove(key);
            }
        }
    }

    private void CleanupExpired()
    {
        if (_disposed)
            return;

        var expiredKeys = _cache
            .Where(x => x.Value.IsExpired)
            .Select(x => x.Key)
            .ToList();

        foreach (var key in expiredKeys)
        {
            if (!_cache.TryRemove(key, out var entry))
                continue;

            Interlocked.Add(ref _currentSizeBytes, -entry.Value.Length);

            RemoveKeyFromTags(key);
        }
    }

    private static Regex PatternToRegex(string pattern)
    {
        var regexPattern = "^" + Regex.Escape(pattern)
            .Replace("\\*", ".*")
            .Replace("\\?", ".") + "$";

        return new Regex(regexPattern,
            RegexOptions.Compiled);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        _cleanupTimer.Dispose();
        _cache.Clear();
        _tags.Clear();
    }

    #endregion

    /// <summary>
    /// Internal entry for memory storage.
    /// </summary>
    private sealed class MemoryStorageEntry
    {
        public required string Key { get; init; }
        public required byte[] Value { get; init; }
        public required DateTimeOffset CreatedAt { get; init; }
        public DateTimeOffset LastAccessedAt { get; set; }
        public DateTimeOffset? ExpiresAt { get; set; }
        public TimeSpan? SlidingExpiration { get; set; }
        public long AccessCount { get; set; }

        public bool IsExpired => ExpiresAt.HasValue && ExpiresAt.Value < DateTimeOffset.UtcNow;
    }
}