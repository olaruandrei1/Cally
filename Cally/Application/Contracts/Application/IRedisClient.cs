using Cally.Domain.Enums;

namespace Cally.Application.Contracts.Application;

/// <summary>
/// Abstraction over Redis client implementations.
/// Allows users to bring their own Redis client (StackExchange.Redis, etc.).
/// Cally provides a default implementation using StackExchange.Redis,
/// but users can implement this interface for custom clients.
/// </summary>
/// <example>
/// // Using default StackExchange.Redis implementation
/// services.AddCally()
///     .WithRedisConnection("localhost:6379");
/// 
/// // Using custom client implementation
/// services.AddCally()
///     .WithRedisClient&lt;MyCustomRedisClient&gt;();
/// </example>
public interface IRedisClient : IAsyncDisposable
{
    #region Connection

    /// <summary>
    /// Gets whether the client is currently connected to Redis.
    /// </summary>
    bool IsConnected { get; }

    /// <summary>
    /// Gets the current connection status.
    /// </summary>
    RedisConnectionStatus ConnectionStatus { get; }

    /// <summary>
    /// Establishes connection to Redis server.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task ConnectAsync(CancellationToken ct = default);

    /// <summary>
    /// Closes the connection to Redis server.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task DisconnectAsync(CancellationToken ct = default);

    /// <summary>
    /// Pings the Redis server to check connectivity.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Round-trip time to server.</returns>
    Task<TimeSpan> PingAsync(CancellationToken ct = default);

    #endregion

    #region String Operations

    /// <summary>
    /// Gets a string value by key.
    /// Redis command: GET
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The value, or null if key doesn't exist.</returns>
    Task<byte[]?> StringGetAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Gets multiple string values by keys.
    /// Redis command: MGET
    /// </summary>
    /// <param name="keys">The keys.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Array of values in same order as keys. Null for missing keys.</returns>
    Task<byte[]?[]> StringGetAsync(IEnumerable<string> keys, CancellationToken ct = default);

    /// <summary>
    /// Sets a string value.
    /// Redis command: SET
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <param name="expiry">Optional expiration time.</param>
    /// <param name="when">Condition for setting (Always, NotExists, Exists).</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if value was set.</returns>
    Task<bool> StringSetAsync(string key, byte[] value, TimeSpan? expiry = null, SetCondition when = SetCondition.Always, CancellationToken ct = default);

    /// <summary>
    /// Sets multiple string values.
    /// Redis command: MSET
    /// </summary>
    /// <param name="values">Key-value pairs to set.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task StringSetAsync(IDictionary<string, byte[]> values, CancellationToken ct = default);

    #endregion

    #region Key Operations

    /// <summary>
    /// Deletes a key.
    /// Redis command: DEL
    /// </summary>
    /// <param name="key">The key to delete.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if key was deleted.</returns>
    Task<bool> KeyDeleteAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Deletes multiple keys.
    /// Redis command: DEL
    /// </summary>
    /// <param name="keys">The keys to delete.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Number of keys deleted.</returns>
    Task<long> KeyDeleteAsync(IEnumerable<string> keys, CancellationToken ct = default);

    /// <summary>
    /// Checks if a key exists.
    /// Redis command: EXISTS
    /// </summary>
    /// <param name="key">The key to check.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<bool> KeyExistsAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Sets expiration on a key.
    /// Redis command: EXPIRE
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="expiry">Expiration time from now.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<bool> KeyExpireAsync(string key, TimeSpan expiry, CancellationToken ct = default);

    /// <summary>
    /// Gets time to live for a key.
    /// Redis command: TTL
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<TimeSpan?> KeyTimeToLiveAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Removes expiration from a key.
    /// Redis command: PERSIST
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<bool> KeyPersistAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Scans for keys matching a pattern.
    /// Redis command: SCAN
    /// </summary>
    /// <param name="pattern">Pattern to match (supports * and ?).</param>
    /// <param name="pageSize">Number of keys to return per scan iteration.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    IAsyncEnumerable<string> KeyScanAsync(string pattern, int pageSize = 100, CancellationToken ct = default);

    #endregion

    #region Set Operations (for tags)

    /// <summary>
    /// Adds members to a set.
    /// Redis command: SADD
    /// </summary>
    /// <param name="key">The set key.</param>
    /// <param name="members">Members to add.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<long> SetAddAsync(string key, IEnumerable<string> members, CancellationToken ct = default);

    /// <summary>
    /// Gets all members of a set.
    /// Redis command: SMEMBERS
    /// </summary>
    /// <param name="key">The set key.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<IReadOnlyList<string>> SetMembersAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Removes members from a set.
    /// Redis command: SREM
    /// </summary>
    /// <param name="key">The set key.</param>
    /// <param name="members">Members to remove.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<long> SetRemoveAsync(string key, IEnumerable<string> members, CancellationToken ct = default);

    #endregion

    #region Server Operations

    /// <summary>
    /// Gets Redis server information.
    /// Redis command: INFO
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<IDictionary<string, string>> GetServerInfoAsync(CancellationToken ct = default);

    /// <summary>
    /// Gets total number of keys in current database.
    /// Redis command: DBSIZE
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<long> GetDatabaseSizeAsync(CancellationToken ct = default);

    /// <summary>
    /// Flushes all keys from current database.
    /// Redis command: FLUSHDB
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task FlushDatabaseAsync(CancellationToken ct = default);

    #endregion

    #region Locking (for stampede protection)

    /// <summary>
    /// Attempts to acquire a distributed lock.
    /// Uses SET NX with expiration.
    /// </summary>
    /// <param name="lockKey">The lock key.</param>
    /// <param name="lockValue">Unique value to identify lock owner.</param>
    /// <param name="expiry">Lock expiration time.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<bool> LockAcquireAsync(string lockKey, string lockValue, TimeSpan expiry, CancellationToken ct = default);

    /// <summary>
    /// Releases a distributed lock.
    /// Only releases if lockValue matches (using Lua script for atomicity).
    /// </summary>
    /// <param name="lockKey">The lock key.</param>
    /// <param name="lockValue">The value used when acquiring the lock.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<bool> LockReleaseAsync(string lockKey, string lockValue, CancellationToken ct = default);

    /// <summary>
    /// Extends a distributed lock's expiration.
    /// Only extends if lockValue matches.
    /// </summary>
    /// <param name="lockKey">The lock key.</param>
    /// <param name="lockValue">The value used when acquiring the lock.</param>
    /// <param name="expiry">New expiration time from now.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<bool> LockExtendAsync(string lockKey, string lockValue, TimeSpan expiry, CancellationToken ct = default);

    #endregion

    #region Scripting

    /// <summary>
    /// Executes a Lua script on the Redis server.
    /// </summary>
    /// <param name="script">The Lua script.</param>
    /// <param name="keys">Keys used in the script (KEYS array).</param>
    /// <param name="values">Arguments for the script (ARGV array).</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task<string?> ScriptEvaluateAsync(string script, string[]? keys = null, string[]? values = null, CancellationToken ct = default);

    #endregion
}