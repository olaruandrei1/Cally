using Cally.Application.Contracts.Application;
using Cally.Domain.DTOs;
using Cally.Domain.Enums;

namespace Cally.Infrastructure.Storage;

/// <summary>
/// Redis implementation of ICallyStorage.
/// Uses IRedisClient abstraction for actual Redis operations.
/// </summary>
public sealed class RedisStorage : ICallyStorage, IAsyncDisposable
{
    private readonly string _keyPrefix;
    private readonly string _tagPrefix;
    private readonly IRedisClient _client;

    private CallyStorageStatus _status = CallyStorageStatus.Disconnected;
    private bool _disposed;

    /// <inheritdoc />
    public CallyStorageStatus Status => _status;

    /// <summary>
    /// Creates a new RedisStorage instance.
    /// </summary>
    /// <param name="client">The Redis client implementation.</param>
    /// <param name="keyPrefix">Prefix for all cache keys (default: "cally").</param>
    public RedisStorage(IRedisClient client, string keyPrefix = "cally")
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        
        _keyPrefix = keyPrefix;
        _tagPrefix = $"{keyPrefix}:tag";
    }

    #region Connection

    /// <inheritdoc />
    public async Task<bool> IsAvailableAsync(CancellationToken ct = default)
    {
        if (_disposed) return false;

        try
        {
            await _client.PingAsync(ct);
            
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async Task ConnectAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _status = CallyStorageStatus.Connecting;

        try
        {
            await _client.ConnectAsync(ct);
            
            _status = CallyStorageStatus.Connected;
        }
        catch
        {
            _status = CallyStorageStatus.Failed;
            throw;
        }
    }

    /// <inheritdoc />
    public async Task DisconnectAsync(CancellationToken ct = default)
    {
        if (_disposed) return;

        await _client.DisconnectAsync(ct);
        
        _status = CallyStorageStatus.Disconnected;
    }

    #endregion

    #region Basic Operations

    /// <inheritdoc />
    public async Task<byte[]?> GetAsync(string key, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var fullKey = BuildKey(key);
        
        return await _client.StringGetAsync(fullKey, ct);
    }

    /// <inheritdoc />
    public async Task SetAsync(string key, byte[] value, TimeSpan? expiration = null, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var fullKey = BuildKey(key);
        
        await _client.StringSetAsync(fullKey, value, expiration, SetCondition.Always, ct);
    }

    /// <inheritdoc />
    public async Task<bool> SetIfNotExistsAsync(string key, byte[] value, TimeSpan? expiration = null, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var fullKey = BuildKey(key);
        
        return await _client.StringSetAsync(fullKey, value, expiration, SetCondition.NotExists, ct);
    }

    /// <inheritdoc />
    public async Task<bool> SetIfExistsAsync(string key, byte[] value, TimeSpan? expiration = null, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var fullKey = BuildKey(key);
        
        return await _client.StringSetAsync(fullKey, value, expiration, SetCondition.Exists, ct);
    }

    /// <inheritdoc />
    public async Task<bool> RemoveAsync(string key, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var fullKey = BuildKey(key);
        
        await RemoveKeyFromAllTagsAsync(key, ct);
        
        return await _client.KeyDeleteAsync(fullKey, ct);
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(string key, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var fullKey = BuildKey(key);
        
        return await _client.KeyExistsAsync(fullKey, ct);
    }

    #endregion

    #region Batch Operations

    /// <inheritdoc />
    public async Task<IDictionary<string, byte[]>> GetManyAsync(IEnumerable<string> keys, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var keyList = keys.Distinct().ToList();
        
        if (keyList.Count.Equals(0))
            return new Dictionary<string, byte[]>();

        var fullKeys = keyList.Select(BuildKey).ToList();
        var values = await _client.StringGetAsync(fullKeys, ct);

        Dictionary<string, byte[]> result = new();
        
        for (var i = 0; i < keyList.Count; i++)
            if (values[i] is not null)
                result[keyList[i]] = values[i]!;

        return result;
    }

    /// <inheritdoc />
    public async Task SetManyAsync(IDictionary<string, byte[]> items, TimeSpan? expiration = null, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (items.Count.Equals(0))
            return;

        var fullKeyItems = items.ToDictionary(
            kvp => BuildKey(kvp.Key),
            kvp => kvp.Value
        );

        await _client.StringSetAsync(fullKeyItems, ct);

        if (expiration.HasValue)
            foreach (var key in fullKeyItems.Keys)
                await _client.KeyExpireAsync(key, expiration.Value, ct);
    }

    /// <inheritdoc />
    public async Task<int> RemoveManyAsync(IEnumerable<string> keys, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var keyList = keys.Distinct().ToList();
        
        if (keyList.Count.Equals(0)) 
            return 0;

        foreach (var key in keyList)
            await RemoveKeyFromAllTagsAsync(key, ct);

        var fullKeys = keyList.Select(BuildKey);
        var removed = await _client.KeyDeleteAsync(fullKeys, ct);

        return (int)removed;
    }

    #endregion

    #region Expiration

    /// <inheritdoc />
    public async Task<TimeSpan?> GetTimeToLiveAsync(string key, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var fullKey = BuildKey(key);
        
        return await _client.KeyTimeToLiveAsync(fullKey, ct);
    }

    /// <inheritdoc />
    public async Task<bool> SetExpirationAsync(string key, TimeSpan expiration, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var fullKey = BuildKey(key);
        
        return await _client.KeyExpireAsync(fullKey, expiration, ct);
    }

    /// <inheritdoc />
    public async Task<bool> PersistAsync(string key, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var fullKey = BuildKey(key);
        
        return await _client.KeyPersistAsync(fullKey, ct);
    }

    #endregion

    #region Tags

    /// <inheritdoc />
    public async Task AddTagsAsync(string key, IEnumerable<string> tags, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var tagList = tags.ToList();
        if (tagList.Count.Equals(0))
            return;

        foreach (var tagKey in tagList.Select(tag => BuildTagKey(tag)))
            await _client.SetAddAsync(tagKey, [key], ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetKeysByTagAsync(string tag, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var tagKey = BuildTagKey(tag);
        
        return await _client.SetMembersAsync(tagKey, ct);
    }

    /// <inheritdoc />
    public async Task<int> InvalidateTagAsync(string tag, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var tagKey = BuildTagKey(tag);
        var keys = await _client.SetMembersAsync(tagKey, ct);

        if (keys.Count.Equals(0))
            return 0;

        var fullKeys = keys.Select(BuildKey);
        var removed = await _client.KeyDeleteAsync(fullKeys, ct);

        await _client.KeyDeleteAsync(tagKey, ct);

        return (int)removed;
    }

    #endregion

    #region Key Scanning

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetKeysAsync(string pattern, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var fullPattern = BuildKey(pattern);
        var keys = new List<string>();
        var prefixLength = _keyPrefix.Length + 1; 

        await foreach (var key in _client.KeyScanAsync(fullPattern, 100, ct))
            if (key.Length > prefixLength)
                keys.Add(key[prefixLength..]);

        return keys;
    }

    /// <inheritdoc />
    public async Task<long> GetKeyCountAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return await _client.GetDatabaseSizeAsync(ct);
    }

    #endregion

    #region Diagnostics

    /// <inheritdoc />
    public async Task<CallyStorageInfo> GetInfoAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var serverInfo = await _client.GetServerInfoAsync(ct);
        var keyCount = await _client.GetDatabaseSizeAsync(ct);

        serverInfo.TryGetValue("used_memory", out var usedMemoryStr);
        serverInfo.TryGetValue("maxmemory", out var maxMemoryStr);

        long.TryParse(usedMemoryStr, out var usedMemory);
        long.TryParse(maxMemoryStr, out var maxMemory);

        return new CallyStorageInfo
        {
            KeyCount = keyCount,
            MemoryUsedBytes = usedMemory,
            MemoryMaxBytes = maxMemory > 0 ? maxMemory : null,
            ProviderType = "Redis",
            IsWritable = _client.IsConnected,
            Metadata = serverInfo
        };
    }

    public async Task FlushAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await _client.FlushDatabaseAsync(ct);
    }

    #endregion

    #region Utilities

    private string BuildKey(string key) => $"{_keyPrefix}:{key}";

    private string BuildTagKey(string tag) => $"{_tagPrefix}:{tag}";

    private async Task RemoveKeyFromAllTagsAsync(string key, CancellationToken ct)
    {
        var tagPattern = $"{_tagPrefix}:*";

        await foreach (var tagKey in _client.KeyScanAsync(tagPattern, 100, ct))
            await _client.SetRemoveAsync(tagKey, new[] { key }, ct);
    }

    #endregion Utilities

    #region Dispose

    public async ValueTask DisposeAsync()
    {
        if (_disposed) 
            return;
        
        _disposed = true;

        await _client.DisposeAsync();
        
        _status = CallyStorageStatus.Disconnected;
    }

    #endregion
}