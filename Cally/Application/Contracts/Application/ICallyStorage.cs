using Cally.Domain.DTOs;
using Cally.Domain.Enums;

namespace Cally.Application.Contracts.Application;

/// <summary>
/// Low-level storage abstraction for cache operations.
/// Implemented by RedisStorage and MemoryStorage.
/// Handles raw byte operations - serialization is done at a higher level.
/// </summary>
public interface ICallyStorage
{
    #region Connection

    /// <summary>
    /// Gets the current status of the storage connection.
    /// </summary>
    CallyStorageStatus Status { get; }

    /// <summary>
    /// Checks if the storage is currently available and responsive.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if storage is healthy and responsive.</returns>
    Task<bool> IsAvailableAsync(CancellationToken ct = default);

    /// <summary>
    /// Attempts to establish connection to the storage.
    /// For Redis: connects to server. For Memory: always succeeds.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task ConnectAsync(CancellationToken ct = default);

    /// <summary>
    /// Gracefully disconnects from the storage.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task DisconnectAsync(CancellationToken ct = default);

    #endregion

    #region Basic Operations

    /// <summary>
    /// Retrieves raw bytes from storage by key.
    /// </summary>
    /// <param name="key">The storage key.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The stored bytes, or null if key doesn't exist.</returns>
    Task<byte[]?> GetAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Stores raw bytes in storage.
    /// </summary>
    /// <param name="key">The storage key.</param>
    /// <param name="value">The bytes to store.</param>
    /// <param name="expiration">Optional expiration time.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task SetAsync(string key, byte[] value, TimeSpan? expiration = null, CancellationToken ct = default);

    /// <summary>
    /// Stores raw bytes only if the key doesn't already exist.
    /// </summary>
    /// <param name="key">The storage key.</param>
    /// <param name="value">The bytes to store.</param>
    /// <param name="expiration">Optional expiration time.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if value was set, false if key already existed.</returns>
    Task<bool> SetIfNotExistsAsync(string key, byte[] value, TimeSpan? expiration = null, CancellationToken ct = default);

    /// <summary>
    /// Stores raw bytes only if the key already exists.
    /// </summary>
    /// <param name="key">The storage key.</param>
    /// <param name="value">The bytes to store.</param>
    /// <param name="expiration">Optional expiration time.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if value was updated, false if key didn't exist.</returns>
    Task<bool> SetIfExistsAsync(string key, byte[] value, TimeSpan? expiration = null, CancellationToken ct = default);

    /// <summary>
    /// Removes a key from storage.
    /// </summary>
    /// <param name="key">The storage key.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if key existed and was removed.</returns>
    Task<bool> RemoveAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Checks if a key exists in storage.
    /// </summary>
    /// <param name="key">The storage key.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if key exists.</returns>
    Task<bool> ExistsAsync(string key, CancellationToken ct = default);

    #endregion

    #region Batch Operations

    /// <summary>
    /// Retrieves multiple values from storage in a single operation.
    /// </summary>
    /// <param name="keys">The storage keys.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Dictionary of key-value pairs. Missing keys are not included.</returns>
    Task<IDictionary<string, byte[]>> GetManyAsync(IEnumerable<string> keys, CancellationToken ct = default);

    /// <summary>
    /// Stores multiple values in storage in a single operation.
    /// </summary>
    /// <param name="items">Dictionary of key-value pairs to store.</param>
    /// <param name="expiration">Optional expiration time for all items.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task SetManyAsync(IDictionary<string, byte[]> items, TimeSpan? expiration = null, CancellationToken ct = default);

    /// <summary>
    /// Removes multiple keys from storage in a single operation.
    /// </summary>
    /// <param name="keys">The storage keys to remove.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Number of keys that were actually removed.</returns>
    Task<int> RemoveManyAsync(IEnumerable<string> keys, CancellationToken ct = default);

    #endregion

    #region Expiration

    /// <summary>
    /// Gets the remaining time until a key expires.
    /// </summary>
    /// <param name="key">The storage key.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Time until expiration, null if key doesn't exist or has no expiration.</returns>
    Task<TimeSpan?> GetTimeToLiveAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Updates the expiration time for a key.
    /// </summary>
    /// <param name="key">The storage key.</param>
    /// <param name="expiration">New expiration time from now.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if key exists and expiration was set.</returns>
    Task<bool> SetExpirationAsync(string key, TimeSpan expiration, CancellationToken ct = default);

    /// <summary>
    /// Removes the expiration from a key, making it persistent.
    /// </summary>
    /// <param name="key">The storage key.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if key exists and expiration was removed.</returns>
    Task<bool> PersistAsync(string key, CancellationToken ct = default);

    #endregion

    #region Tags

    /// <summary>
    /// Associates tags with a key for bulk invalidation.
    /// </summary>
    /// <param name="key">The storage key.</param>
    /// <param name="tags">Tags to associate.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task AddTagsAsync(string key, IEnumerable<string> tags, CancellationToken ct = default);

    /// <summary>
    /// Gets all keys associated with a tag.
    /// </summary>
    /// <param name="tag">The tag to search for.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Collection of keys with the specified tag.</returns>
    Task<IReadOnlyList<string>> GetKeysByTagAsync(string tag, CancellationToken ct = default);

    /// <summary>
    /// Removes all keys associated with a tag.
    /// </summary>
    /// <param name="tag">The tag to invalidate.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Number of keys that were removed.</returns>
    Task<int> InvalidateTagAsync(string tag, CancellationToken ct = default);

    #endregion

    #region Key Scanning

    /// <summary>
    /// Finds all keys matching a pattern.
    /// Pattern supports * (any characters) and ? (single character).
    /// </summary>
    /// <param name="pattern">Key pattern to match (e.g., "user:*", "cache:?:data").</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Collection of matching keys.</returns>
    Task<IReadOnlyList<string>> GetKeysAsync(string pattern, CancellationToken ct = default);

    /// <summary>
    /// Gets the total number of keys in storage.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Total key count.</returns>
    Task<long> GetKeyCountAsync(CancellationToken ct = default);

    #endregion

    #region Diagnostics

    /// <summary>
    /// Gets current memory usage information.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Memory usage details.</returns>
    Task<CallyStorageInfo> GetInfoAsync(CancellationToken ct = default);

    /// <summary>
    /// Clears all keys from storage.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task FlushAsync(CancellationToken ct = default);

    #endregion
}