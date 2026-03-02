using System.Collections.Concurrent;
using System.Threading.Channels;
using Cally.Application.Contracts.Application;
using Cally.Application.Contracts.Infrastructure;
using Cally.Domain.Channels;
using Cally.Domain.DTOs;
using Cally.Domain.Entities;
using Cally.Domain.Enums;
using Cally.Domain.Exceptions;
using Cally.Infrastructure.Locking;

namespace Cally.Application.Implementations;

/// <summary>
/// Main implementation of ICally(the entry point for all cache operations).
/// </summary>
public sealed class Cally : ICally, IAsyncDisposable
{
    private readonly ICallyStorage _primaryStorage;
    private readonly ICallyStorage _fallbackStorage;
    private readonly ICallySerializer _serializer;
    private readonly ILockManager _lockManager;
    private readonly CallyConfiguration _configuration;
    private readonly ChannelWriter<FallbackSyncCommand>? _syncChannelWriter;
    private readonly IFallbackSyncState? _fallbackSyncState;


    private readonly ConcurrentDictionary<Type, object> _tables = new();
    private readonly ConcurrentDictionary<Type, TableMetadata> _tableMetadata = new();

    private long _totalHits;
    private long _totalMisses;
    private long _evictionCount;
    private long _expiredCount;

    private DateTimeOffset? _primaryLastAccessAt;
    private DateTimeOffset? _fallbackLastAccessAt;

    private readonly DateTimeOffset _startedAt = DateTimeOffset.UtcNow;

    private bool _disposed;

    /// <summary>
    /// Creates a new Cally instance.
    /// </summary>
    internal Cally(
        ICallyStorage primaryStorage,
        ICallyStorage fallbackStorage,
        ICallySerializer serializer,
        ILockManager lockManager,
        CallyConfiguration configuration,
        ChannelWriter<FallbackSyncCommand>? syncChannelWriter = null,
        IFallbackSyncState? fallbackSyncState = null
    )
    {
        _primaryStorage = primaryStorage ?? throw new ArgumentNullException(nameof(primaryStorage));
        _fallbackStorage = fallbackStorage ?? throw new ArgumentNullException(nameof(fallbackStorage));
        _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        _lockManager = lockManager ?? throw new ArgumentNullException(nameof(lockManager));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _syncChannelWriter = syncChannelWriter;
        _fallbackSyncState = fallbackSyncState;
    }

    #region Basic Operations

    /// <inheritdoc />
    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        ValidateNotDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var bytes = await GetBytesWithFallbackAsync(key, ct);

        if (bytes is null)
        {
            Interlocked.Increment(ref _totalMisses);

            return default;
        }

        Interlocked.Increment(ref _totalHits);

        return _serializer.Deserialize<T>(bytes);
    }

    /// <inheritdoc />
    public async Task SetAsync<T>(string key, T value, CancellationToken ct = default)
    {
        ValidateNotDisposed();

        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);

        var bytes = _serializer.Serialize(value);

        await SetBytesWithFallbackAsync(key, bytes, _configuration.DefaultExpiration, ct);
    }

    /// <inheritdoc />
    public async Task<bool> RemoveAsync(string key, CancellationToken ct = default)
    {
        ValidateNotDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var primaryResult = false;
        var fallbackResult = false;

        try
        {
            if (await _primaryStorage.IsAvailableAsync(ct))
            {
                primaryResult = await _primaryStorage.RemoveAsync(key, ct);
                _primaryLastAccessAt = DateTimeOffset.UtcNow;
            }
        }
        catch
        {
            /* Primary failed, continue with fallback */
        }

        try
        {
            fallbackResult = await _fallbackStorage.RemoveAsync(key, ct);
            _fallbackLastAccessAt = DateTimeOffset.UtcNow;

            if (_syncChannelWriter is not null)
            {
                var command = new FallbackSyncCommand
                {
                    Key = key,
                    Operation = FallbackSyncOperation.Remove,
                    CreatedAt = DateTimeOffset.UtcNow
                };

                await _syncChannelWriter.WriteAsync(command, ct);
            }
        }
        catch
        {
            /* Fallback also failed */
        }

        return primaryResult || fallbackResult;
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(string key, CancellationToken ct = default)
    {
        ValidateNotDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        try
        {
            if (await _primaryStorage.IsAvailableAsync(ct))
            {
                var exists = await _primaryStorage.ExistsAsync(key, ct);

                _primaryLastAccessAt = DateTimeOffset.UtcNow;

                if (exists)
                    return true;
            }
        }
        catch
        {
            /* Primary failed, try fallback */
        }

        var fallbackExists = await _fallbackStorage.ExistsAsync(key, ct);

        _fallbackLastAccessAt = DateTimeOffset.UtcNow;

        return fallbackExists;
    }

    #endregion

    #region Fluent Operations

    /// <inheritdoc />
    public ICallyOperation<T> Key<T>(string key)
    {
        ValidateNotDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var options = new CallyOperationOptions
        {
            DefaultExpiration = _configuration.DefaultExpiration,
            LockExpiry = _configuration.LockExpiry,
            LockTimeout = _configuration.LockTimeout
        };

        return new CallyOperation<T>(
            key,
            _primaryStorage,
            _fallbackStorage,
            _serializer,
            _lockManager,
            options
        );
    }

    #endregion

    #region Batch Operations

    /// <inheritdoc />
    public Task<CallyBatch<T>> GetManyAsync<T>(params string[] keys)
        => GetManyAsync<T>(keys.AsEnumerable());

    /// <inheritdoc />
    public async Task<CallyBatch<T>> GetManyAsync<T>(IEnumerable<string> keys, CancellationToken ct = default)
    {
        ValidateNotDisposed();
        ArgumentNullException.ThrowIfNull(keys);

        var keyList = keys.Distinct().ToList();

        if (keyList.Count.Equals(0))
        {
            return new CallyBatch<T>
            {
                Found = new Dictionary<string, T>(),
                Missing = Array.Empty<string>()
            };
        }

        Dictionary<string, T> found = new();
        List<string> missing = [];

        IDictionary<string, byte[]>? primaryResults = null;

        try
        {
            if (await _primaryStorage.IsAvailableAsync(ct))
            {
                primaryResults = await _primaryStorage.GetManyAsync(keyList, ct);
                
                _primaryLastAccessAt = DateTimeOffset.UtcNow;
            }
        }
        catch
        {
            /* Primary failed */
        }

        List<string> keysToCheckInFallback = [];

        if (primaryResults is not null)
        {
            foreach (var key in keyList)
            {
                if (primaryResults.TryGetValue(key, out var bytes))
                {
                    var value = _serializer.Deserialize<T>(bytes);
                    if (value is not null)
                    {
                        found[key] = value;
                        
                        Interlocked.Increment(ref _totalHits);
                        
                        continue;
                    }
                }

                keysToCheckInFallback.Add(key);
            }
        }
        else
        {
            keysToCheckInFallback = keyList;
        }

        if (keysToCheckInFallback.Count > 0)
        {
            try
            {
                var fallbackResults = await _fallbackStorage.GetManyAsync(keysToCheckInFallback, ct);
                _fallbackLastAccessAt = DateTimeOffset.UtcNow;

                foreach (var key in keysToCheckInFallback)
                {
                    if (fallbackResults.TryGetValue(key, out var bytes))
                    {
                        var value = _serializer.Deserialize<T>(bytes);

                        if (value is not null)
                        {
                            found[key] = value;
                            
                            Interlocked.Increment(ref _totalHits);
                            
                            continue;
                        }
                    }

                    missing.Add(key);
                    
                    Interlocked.Increment(ref _totalMisses);
                }
            }
            catch
            {
                missing.AddRange(keysToCheckInFallback);
                
                Interlocked.Add(ref _totalMisses, keysToCheckInFallback.Count);
            }
        }

        return new CallyBatch<T>
        {
            Found = found,
            Missing = missing
        };
    }

    /// <inheritdoc />
    public Task SetManyAsync<T>(params (string key, T value)[] items)
    => SetManyAsync(items.ToDictionary(x => x.key, x => x.value));

    /// <inheritdoc />
    public async Task SetManyAsync<T>(IDictionary<string, T> items, CancellationToken ct = default)
    {
        ValidateNotDisposed();
        ArgumentNullException.ThrowIfNull(items);

        if (items.Count.Equals(0))
            return;

        var bytesDict = items.ToDictionary(
            kvp => kvp.Key,
            kvp => _serializer.Serialize(kvp.Value)
        );

        try
        {
            if (await _primaryStorage.IsAvailableAsync(ct))
            {
                await _primaryStorage.SetManyAsync(bytesDict, _configuration.DefaultExpiration, ct);
                _primaryLastAccessAt = DateTimeOffset.UtcNow;
                return;
            }
        }
        catch
        {
            /* Primary failed, use fallback */
        }

        await _fallbackStorage.SetManyAsync(bytesDict, _configuration.DefaultExpiration, ct);
        _fallbackLastAccessAt = DateTimeOffset.UtcNow;
    }

    /// <inheritdoc />
    public Task<int> RemoveManyAsync(params string[] keys)
    => RemoveManyAsync(keys.AsEnumerable());

    /// <inheritdoc />
    public async Task<int> RemoveManyAsync(IEnumerable<string> keys, CancellationToken ct = default)
    {
        ValidateNotDisposed();
        ArgumentNullException.ThrowIfNull(keys);

        var keyList = keys.Distinct().ToList();

        if (keyList.Count.Equals(0))
            return 0;

        var totalRemoved = 0;

        try
        {
            if (await _primaryStorage.IsAvailableAsync(ct))
            {
                totalRemoved += await _primaryStorage.RemoveManyAsync(keyList, ct);
                _primaryLastAccessAt = DateTimeOffset.UtcNow;
            }
        }
        catch
        {
            /* Primary failed */
        }

        try
        {
            totalRemoved += await _fallbackStorage.RemoveManyAsync(keyList, ct);
            _fallbackLastAccessAt = DateTimeOffset.UtcNow;

            if (_syncChannelWriter is not null)
            {
                foreach (var key in keyList)
                {
                    var command = new FallbackSyncCommand
                    {
                        Key = key,
                        Operation = FallbackSyncOperation.Remove,
                        CreatedAt = DateTimeOffset.UtcNow
                    };

                    await _syncChannelWriter.WriteAsync(command, ct);
                }
            }
        }
        catch
        {
            /* Fallback also failed */
        }

        return totalRemoved;
    }

    #endregion

    #region Tag Operations

    /// <inheritdoc />
    public async Task<int> InvalidateTagAsync(string tag, CancellationToken ct = default)
    {
        ValidateNotDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);

        var totalInvalidated = 0;

        try
        {
            if (await _primaryStorage.IsAvailableAsync(ct))
            {
                totalInvalidated += await _primaryStorage.InvalidateTagAsync(tag, ct);
                _primaryLastAccessAt = DateTimeOffset.UtcNow;
            }
        }
        catch
        {
            /* Primary failed */
        }

        try
        {
            totalInvalidated += await _fallbackStorage.InvalidateTagAsync(tag, ct);
            _fallbackLastAccessAt = DateTimeOffset.UtcNow;
        }
        catch
        {
            /* Fallback also failed */
        }

        return totalInvalidated;
    }

    /// <inheritdoc />
    public async Task<int> InvalidateTagsAsync(IEnumerable<string> tags, CancellationToken ct = default)
    {
        ValidateNotDisposed();
        ArgumentNullException.ThrowIfNull(tags);

        var totalInvalidated = 0;

        foreach (var tag in tags.Distinct())
        {
            totalInvalidated += await InvalidateTagAsync(tag, ct);
        }

        return totalInvalidated;
    }

    #endregion

    #region Table Operations

    /// <inheritdoc />
    public ICallyTable<T> Table<T>() where T : class
    {
        ValidateNotDisposed();

        var type = typeof(T);

        if (!_tableMetadata.TryGetValue(type, out var metadata))
        {
            throw new TableNotRegisteredException(type);
        }

        return (ICallyTable<T>)_tables.GetOrAdd(type, _ =>
            new CallyTable<T>(
                _primaryStorage,
                _fallbackStorage,
                _serializer,
                metadata)
        );
    }

    /// <summary>
    /// Registers a table type. Called during configuration.
    /// </summary>
    internal void RegisterTable<T>(TableMetadata metadata) where T : class
    {
        var type = typeof(T);
        
        _tableMetadata[type] = metadata;
    }

    #endregion

    #region Distributed Locking

    /// <inheritdoc />
    public async Task<ICallyLock?> TryAcquireLockAsync(string key, TimeSpan expiry, CancellationToken ct = default)
    {
        ValidateNotDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return await _lockManager.TryAcquireAsync($"user:{key}", expiry, ct);
    }

    /// <inheritdoc />
    public async Task<ICallyLock> AcquireLockAsync(string key, TimeSpan expiry, TimeSpan timeout,
        CancellationToken ct = default)
    {
        ValidateNotDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return await _lockManager.AcquireAsync($"user:{key}", expiry, timeout, ct);
    }

    #endregion

    #region Diagnostics

    /// <inheritdoc />
    public CallyHealth GetHealth()
    {
        ValidateNotDisposed();

        var primaryStatus = _primaryStorage.Status;
        var fallbackStatus = _fallbackStorage.Status;

        var overallStatus = (primaryStatus, fallbackStatus) switch
        {
            (CallyStorageStatus.Connected, _) => CallyHealthStatus.Healthy,
            (_, CallyStorageStatus.Connected) => CallyHealthStatus.Degraded,
            _ => CallyHealthStatus.Unhealthy
        };

        return new CallyHealth
        {
            Status = overallStatus,
            Primary = new CallyStorageHealth
            {
                Status = primaryStatus,
                StorageType = _configuration.PrimaryStorageType,
                LastAccessAt = _primaryLastAccessAt
            },
            Fallback = new CallyStorageHealth
            {
                Status = fallbackStatus,
                StorageType = _configuration.FallbackStorageType,
                LastAccessAt = _fallbackLastAccessAt
            },
            PendingSyncCount = _fallbackSyncState?.PendingCount ?? 0,
            LastSyncAt = _fallbackSyncState?.LastSyncAt,
            LastSyncFailureAt = _fallbackSyncState?.LastSyncFailureAt,
            LastSyncError = _fallbackSyncState?.LastSyncError
        };
    }

    /// <inheritdoc />
    public async Task<CallyStats> GetStatsAsync(CancellationToken ct = default)
    {
        ValidateNotDisposed();

        var primaryInfo = await _primaryStorage.GetInfoAsync(ct);
        var tableStats = await GetTableStatsAsync(ct);

        return new CallyStats
        {
            TotalHits = Interlocked.Read(ref _totalHits),
            TotalMisses = Interlocked.Read(ref _totalMisses),
            EntryCount = primaryInfo.KeyCount,
            MemoryUsedBytes = primaryInfo.MemoryUsedBytes,
            MemoryMaxBytes = primaryInfo.MemoryMaxBytes,
            EvictionCount = Interlocked.Read(ref _evictionCount),
            ExpiredCount = Interlocked.Read(ref _expiredCount),
            CollectionStartedAt = _startedAt,
            TableStats = tableStats
        };
    }

    private async Task<Dictionary<string, CallyTableStats>> GetTableStatsAsync(CancellationToken ct)
    {
        var stats = new Dictionary<string, CallyTableStats>();

        foreach (var (_, metadata) in _tableMetadata)
        {
            var memoryUsed = await EstimateTableMemoryAsync(metadata.TableName, ct);

            stats[metadata.TableName] = new CallyTableStats
            {
                TableName = metadata.TableName,
                EntityCount = metadata.EntityCount,
                IndexCount = metadata.IndexedProperties.Length,
                MemoryUsedBytes = memoryUsed
            };
        }

        return stats;
    }

    private async Task<long> EstimateTableMemoryAsync(string tableName, CancellationToken ct)
    {
        try
        {
            var pattern = $"cally:tbl:{tableName}:*";
            var keys = await _primaryStorage.GetKeysAsync(pattern, ct);

            if (keys.Count == 0)
                return 0;

            var sampleSize = Math.Min(10, keys.Count);
            var sampleKeys = keys.Take(sampleSize).ToList();
            var sampleData = await _primaryStorage.GetManyAsync(sampleKeys, ct);

            if (sampleData.Count == 0)
                return 0;

            var avgSize = sampleData.Values.Average(b => b.Length);
            return (long)(avgSize * keys.Count);
        }
        catch
        {
            return 0;
        }
    }

    #endregion

    #region Private Methods

    private async Task<byte[]?> GetBytesWithFallbackAsync(string key, CancellationToken ct)
    {
        /* Try primary first */
        try
        {
            if (await _primaryStorage.IsAvailableAsync(ct))
            {
                var result = await _primaryStorage.GetAsync(key, ct);
                _primaryLastAccessAt = DateTimeOffset.UtcNow;

                if (result is not null)
                    return result;
            }
        }
        catch
        {
            /* Primary failed, try fallback */
        }

        /* Try fallback */
        var fallbackResult = await _fallbackStorage.GetAsync(key, ct);
        _fallbackLastAccessAt = DateTimeOffset.UtcNow;

        return fallbackResult;
    }

    private async Task SetBytesWithFallbackAsync(string key, byte[] bytes, TimeSpan? expiration, CancellationToken ct)
    {
        try
        {
            if (await _primaryStorage.IsAvailableAsync(ct))
            {
                await _primaryStorage.SetAsync(key, bytes, expiration, ct);
                
                _primaryLastAccessAt = DateTimeOffset.UtcNow;
                
                return;
            }
        }
        catch
        {
            /* Primary failed, use fallback */
        }

        /* Check fallback capacity */
        var fallbackInfo = await _fallbackStorage.GetInfoAsync(ct);
        
        if (!fallbackInfo.IsWritable)
        {
            throw new StorageFullException(
                _configuration.FallbackStorageType,
                fallbackInfo.MemoryUsedBytes,
                fallbackInfo.MemoryMaxBytes ?? 0);
        }

        await _fallbackStorage.SetAsync(key, bytes, expiration, ct);
        
        _fallbackLastAccessAt = DateTimeOffset.UtcNow;

        if (_syncChannelWriter is not null)
        {
            FallbackSyncCommand command = new()
            {
                Key = key,
                Operation = FallbackSyncOperation.Set,
                CreatedAt = DateTimeOffset.UtcNow,
                Value = bytes,
                Expiration = expiration
            };

            await _syncChannelWriter.WriteAsync(command, ct);
        }
    }

    private void ValidateNotDisposed()
    => ObjectDisposedException.ThrowIf(_disposed, this);

    #endregion

    #region IAsyncDisposable

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        if (_lockManager is IDisposable disposableLockManager)
        {
            disposableLockManager.Dispose();
        }

        switch (_primaryStorage)
        {
            case IAsyncDisposable asyncDisposablePrimary:
                await asyncDisposablePrimary.DisposeAsync();
                break;
            case IDisposable disposablePrimary:
                disposablePrimary.Dispose();
                break;
        }

        switch (_fallbackStorage)
        {
            case IAsyncDisposable asyncDisposableFallback:
                await asyncDisposableFallback.DisposeAsync();
                break;
            case IDisposable disposableFallback:
                disposableFallback.Dispose();
                break;
        }

        _tables.Clear();
        _tableMetadata.Clear();
    }

    #endregion
}

/// <summary>
/// Internal configuration passed to Cally instance.
/// </summary>
internal sealed class CallyConfiguration
{
    public required CallyStorage PrimaryStorageType { get; init; }
    public required CallyStorage FallbackStorageType { get; init; }
    public TimeSpan? DefaultExpiration { get; init; }
    public TimeSpan LockExpiry { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan LockTimeout { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan FallbackRetryPeriod { get; init; } = TimeSpan.FromMinutes(5);
}