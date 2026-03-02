using Cally.Application.Contracts.Application;
using Cally.Application.Contracts.Infrastructure;
using Cally.Domain.Exceptions;
using Cally.Infrastructure.Locking;

namespace Cally.Application.Implementations;

/// <summary>
/// Implementation of fluent cache operations for a specific key.
/// </summary>
/// <typeparam name="T">The type of the cached value.</typeparam>
internal sealed class CallyOperation<T> : ICallyOperation<T>
{
    private readonly string _key;
    private readonly ICallyStorage _primaryStorage;
    private readonly ICallyStorage _fallbackStorage;
    private readonly ICallySerializer _serializer;
    private readonly ILockManager _lockManager;
    private readonly CallyOperationOptions _globalOptions;

    // Operation-specific options (set via fluent methods)
    private TimeSpan? _expiration;
    private DateTimeOffset? _absoluteExpiration;
    private TimeSpan? _slidingExpiration;
    private string[]? _tags;
    private bool _onlyPrimary;
    private bool _onlyFallback;

    internal CallyOperation(
        string key,
        ICallyStorage primaryStorage,
        ICallyStorage fallbackStorage,
        ICallySerializer serializer,
        ILockManager lockManager,
        CallyOperationOptions globalOptions
    )
    {
        _key = key ?? throw new ArgumentNullException(nameof(key));
        _primaryStorage = primaryStorage ?? throw new ArgumentNullException(nameof(primaryStorage));
        _fallbackStorage = fallbackStorage ?? throw new ArgumentNullException(nameof(fallbackStorage));
        _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        _lockManager = lockManager ?? throw new ArgumentNullException(nameof(lockManager));
        _globalOptions = globalOptions ?? throw new ArgumentNullException(nameof(globalOptions));
    }

    #region Configuration (Chainable)

    /// <inheritdoc />
    public ICallyOperation<T> WithExpiration(TimeSpan expiration)
    {
        _expiration = expiration;
        
        return this;
    }

    /// <inheritdoc />
    public ICallyOperation<T> WithAbsoluteExpiration(DateTimeOffset expiration)
    {
        _absoluteExpiration = expiration;
        
        return this;
    }

    /// <inheritdoc />
    public ICallyOperation<T> WithSlidingExpiration(TimeSpan expiration)
    {
        _slidingExpiration = expiration;
        
        return this;
    }

    /// <inheritdoc />
    public ICallyOperation<T> WithTags(params string[] tags)
    {
        _tags = tags;
        
        return this;
    }

    /// <inheritdoc />
    public ICallyOperation<T> OnlyInPrimary()
    {
        _onlyPrimary = true;
        _onlyFallback = false;
        
        return this;
    }

    /// <inheritdoc />
    public ICallyOperation<T> OnlyInFallback()
    {
        _onlyFallback = true;
        _onlyPrimary = false;
        
        return this;
    }

    #endregion

    #region Get Operations

    /// <inheritdoc />
    public async Task<T?> GetAsync(CancellationToken ct = default)
    {
        var bytes = await GetBytesAsync(ct);
        
        return bytes is null ? default : _serializer.Deserialize<T>(bytes);
    }

    /// <inheritdoc />
    public async Task<T> GetOrDefaultAsync(T defaultValue, CancellationToken ct = default)
    {
        var result = await GetAsync(ct);
        
        return result ?? defaultValue;
    }

    /// <inheritdoc />
    public async Task<T> GetOrSetAsync(Func<Task<T>> factory, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(factory);

        var existing = await GetAsync(ct);
        
        if (existing is not null)
            return existing;

        var lockKey = $"getorset:{_key}";
        
        await using var lockHandle = await _lockManager.TryAcquireAsync(
            lockKey, 
            _globalOptions.LockExpiry, 
            ct
        );

        if (lockHandle is not null)
        {
            existing = await GetAsync(ct);
            
            if (existing is not null)
                return existing;

            var value = await factory();
            
            await SetAsync(value, ct);
            
            return value;
        }
        else
        {
            var retryCount = 0;
            var maxRetries = (int)(_globalOptions.LockTimeout.TotalMilliseconds / 50);

            while (retryCount < maxRetries)
            {
                await Task.Delay(50, ct);
                
                existing = await GetAsync(ct);
                
                if (existing is not null)
                    return existing;
                
                retryCount++;
            }

            var value = await factory();
            
            await SetAsync(value, ct);
            
            return value;
        }
    }

    /// <inheritdoc />
    public async Task<T> GetOrSetAsync(Func<T> factory, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(factory);

        return await GetOrSetAsync(() => Task.FromResult(factory()), ct);
    }

    /// <inheritdoc />
    public async Task<T> GetOrThrowAsync(CancellationToken ct = default)
    {
        var result = await GetAsync(ct);
        
        return result ?? throw new CallyKeyNotFoundException(_key);
    }

    #endregion

    #region Set Operations

    /// <inheritdoc />
    public async Task SetAsync(T value, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(value);

        var bytes = _serializer.Serialize(value);
        var expiration = GetEffectiveExpiration();

        if (_onlyFallback)
        {
            await _fallbackStorage.SetAsync(_key, bytes, expiration, ct);
        }
        else if (_onlyPrimary)
        {
            await _primaryStorage.SetAsync(_key, bytes, expiration, ct);
        }
        else
        {
            try
            {
                if (await _primaryStorage.IsAvailableAsync(ct))
                {
                    await _primaryStorage.SetAsync(_key, bytes, expiration, ct);
                }
                else
                {
                    await _fallbackStorage.SetAsync(_key, bytes, expiration, ct);
                }
            }
            catch
            {
                await _fallbackStorage.SetAsync(_key, bytes, expiration, ct);
            }
        }

        if (_tags is { Length: > 0 })
        {
            var storage = _onlyFallback ? _fallbackStorage : _primaryStorage;
            
            await storage.AddTagsAsync(_key, _tags, ct);
        }
    }

    /// <inheritdoc />
    public async Task<bool> SetIfNotExistsAsync(T value, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(value);

        var bytes = _serializer.Serialize(value);
        var expiration = GetEffectiveExpiration();

        var storage = GetTargetStorage();
        var result = await storage.SetIfNotExistsAsync(_key, bytes, expiration, ct);

        if (result && _tags is { Length: > 0 })
        {
            await storage.AddTagsAsync(_key, _tags, ct);
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<bool> SetIfExistsAsync(T value, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(value);

        var bytes = _serializer.Serialize(value);
        var expiration = GetEffectiveExpiration();

        var storage = GetTargetStorage();
        return await storage.SetIfExistsAsync(_key, bytes, expiration, ct);
    }

    #endregion

    #region Other Operations

    /// <inheritdoc />
    public async Task<bool> RemoveAsync(CancellationToken ct = default)
    {
        if (_onlyFallback)
        {
            return await _fallbackStorage.RemoveAsync(_key, ct);
        }
        
        if (_onlyPrimary)
        {
            return await _primaryStorage.RemoveAsync(_key, ct);
        }

        var primaryResult = await _primaryStorage.RemoveAsync(_key, ct);
        var fallbackResult = await _fallbackStorage.RemoveAsync(_key, ct);

        return primaryResult || fallbackResult;
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(CancellationToken ct = default)
    {
        if (_onlyFallback)
        {
            return await _fallbackStorage.ExistsAsync(_key, ct);
        }
        
        if (_onlyPrimary)
        {
            return await _primaryStorage.ExistsAsync(_key, ct);
        }

        if (!await _primaryStorage.IsAvailableAsync(ct))
            return await _fallbackStorage.ExistsAsync(_key, ct);
        
        if (await _primaryStorage.ExistsAsync(_key, ct))
            return true;

        return await _fallbackStorage.ExistsAsync(_key, ct);
    }

    /// <inheritdoc />
    public async Task<bool> RefreshAsync(CancellationToken ct = default)
    {
        var storage = GetTargetStorage();
        
        var expiration = GetEffectiveExpiration();

        if (expiration.HasValue)
        {
            return await storage.SetExpirationAsync(_key, expiration.Value, ct);
        }

        return false;
    }

    /// <inheritdoc />
    public async Task<TimeSpan?> GetTimeToLiveAsync(CancellationToken ct = default)
    {
        var storage = GetTargetStorage();
        
        return await storage.GetTimeToLiveAsync(_key, ct);
    }

    #endregion

    #region Utilities

    private async Task<byte[]?> GetBytesAsync(CancellationToken ct)
    {
        if (_onlyFallback)
            return await _fallbackStorage.GetAsync(_key, ct);
        
        if (_onlyPrimary)
            return await _primaryStorage.GetAsync(_key, ct);

        try
        {
            if (await _primaryStorage.IsAvailableAsync(ct))
            {
                var result = await _primaryStorage.GetAsync(_key, ct);
                
                if (result is not null)
                    return result;
            }
        }
        catch
        {
            /* Trying fallback if primary failed */
        }

        return await _fallbackStorage.GetAsync(_key, ct);
    }

    private ICallyStorage GetTargetStorage()
    => _onlyFallback ? _fallbackStorage : _primaryStorage;

    private TimeSpan? GetEffectiveExpiration()
    {
        if (_expiration.HasValue)
            return _expiration;

        if (_absoluteExpiration.HasValue)
            return _absoluteExpiration.Value - DateTimeOffset.UtcNow;

        return _slidingExpiration ?? _globalOptions.DefaultExpiration;
    }

    #endregion
}

/// <summary>
/// Global options passed to CallyOperation instances.
/// </summary>
internal sealed class CallyOperationOptions
{
    public TimeSpan? DefaultExpiration { get; init; }
    public TimeSpan LockExpiry { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan LockTimeout { get; init; } = TimeSpan.FromSeconds(10);
}