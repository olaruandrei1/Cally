using Cally.Application.Contracts.Infrastructure;
using Cally.Domain.DTOs;

namespace Cally.Application.Contracts.Application;

/// <summary>
/// Main entry point for Cally distributed cache operations.
/// Provides key-value caching, table-based micro-ORM, and automatic fallback handling.
/// </summary>
public interface ICally
{
    #region Basic Operations

    /// <summary>
    /// Retrieves a value from the cache by its key.
    /// Automatically handles fallback if primary storage is unavailable.
    /// </summary>
    /// <typeparam name="T">The type of the cached value.</typeparam>
    /// <param name="key">The unique cache key.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The cached value, or default(T) if not found.</returns>
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default);

    /// <summary>
    /// Stores a value in the cache with the specified key.
    /// Uses default expiration settings from CallyOptions.
    /// </summary>
    /// <typeparam name="T">The type of the value to cache.</typeparam>
    /// <param name="key">The unique cache key.</param>
    /// <param name="value">The value to store.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task SetAsync<T>(string key, T value, CancellationToken ct = default);

    /// <summary>
    /// Removes a value from the cache.
    /// Removes from both primary and fallback storage.
    /// </summary>
    /// <param name="key">The cache key to remove.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if the key existed and was removed, false otherwise.</returns>
    Task<bool> RemoveAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Checks if a key exists in the cache.
    /// Checks primary storage first, then fallback if primary is unavailable.
    /// </summary>
    /// <param name="key">The cache key to check.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if the key exists, false otherwise.</returns>
    Task<bool> ExistsAsync(string key, CancellationToken ct = default);

    #endregion

    #region Fluent Operations

    /// <summary>
    /// Starts a fluent operation chain for the specified key.
    /// Allows chaining expiration, tags, and other options before executing.
    /// </summary>
    /// <typeparam name="T">The type of the cached value.</typeparam>
    /// <param name="key">The unique cache key.</param>
    /// <returns>A fluent builder for cache operations.</returns>
    /// <example>
    /// var user = await cally.Key&lt;User&gt;("user:123")
    ///     .WithExpiration(TimeSpan.FromHours(1))
    ///     .WithTags("users", "active")
    ///     .GetOrSetAsync(async () => await db.GetUserAsync(123));
    /// </example>
    ICallyOperation<T> Key<T>(string key);

    #endregion

    #region Batch Operations

    /// <summary>
    /// Retrieves multiple values from the cache in a single operation.
    /// Duplicate keys are automatically deduplicated.
    /// </summary>
    /// <typeparam name="T">The type of the cached values.</typeparam>
    /// <param name="keys">Collection of cache keys to retrieve.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>A batch result containing found values and missing keys.</returns>
    Task<CallyBatch<T>> GetManyAsync<T>(IEnumerable<string> keys, CancellationToken ct = default);

    /// <summary>
    /// Retrieves multiple values from the cache in a single operation.
    /// Duplicate keys are automatically deduplicated.
    /// </summary>
    /// <typeparam name="T">The type of the cached values.</typeparam>
    /// <param name="keys">Cache keys to retrieve.</param>
    /// <returns>A batch result containing found values and missing keys.</returns>
    Task<CallyBatch<T>> GetManyAsync<T>(params string[] keys);

    /// <summary>
    /// Stores multiple values in the cache in a single operation.
    /// Duplicate keys are automatically deduplicated.
    /// </summary>
    /// <typeparam name="T">The type of the values to cache.</typeparam>
    /// <param name="items">Dictionary of key-value pairs to store.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task SetManyAsync<T>(IDictionary<string, T> items, CancellationToken ct = default);

    /// <summary>
    /// Stores multiple values in the cache in a single operation.
    /// Duplicate keys are automatically deduplicated.
    /// </summary>
    /// <typeparam name="T">The type of the values to cache.</typeparam>
    /// <param name="items">Key-value tuples to store.</param>
    /// <returns>A task representing the async operation.</returns>
    /// <example>
    /// await cally.SetManyAsync&lt;User&gt;(
    ///     ("user:1", user1),
    ///     ("user:2", user2),
    ///     ("user:3", user3)
    /// );
    /// </example>
    Task SetManyAsync<T>(params (string key, T value)[] items);

    /// <summary>
    /// Removes multiple values from the cache in a single operation.
    /// </summary>
    /// <param name="keys">Collection of cache keys to remove.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The number of keys that were actually removed.</returns>
    Task<int> RemoveManyAsync(IEnumerable<string> keys, CancellationToken ct = default);

    #endregion

    #region Tag Operations

    /// <summary>
    /// Invalidates (removes) all cache entries with the specified tag.
    /// Useful for bulk invalidation of related cache entries.
    /// </summary>
    /// <param name="tag">The tag to invalidate.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The number of entries that were invalidated.</returns>
    /// <example>
    /// // Invalidate all user-related cache entries
    /// await cally.InvalidateTagAsync("users");
    /// </example>
    Task<int> InvalidateTagAsync(string tag, CancellationToken ct = default);

    /// <summary>
    /// Invalidates all cache entries matching any of the specified tags.
    /// </summary>
    /// <param name="tags">Collection of tags to invalidate.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The number of entries that were invalidated.</returns>
    Task<int> InvalidateTagsAsync(IEnumerable<string> tags, CancellationToken ct = default);

    #endregion

    #region Table Operations (Micro-ORM)

    /// <summary>
    /// Gets a table interface for performing CRUD operations on entities.
    /// Tables must be registered during startup using WithTable&lt;T&gt;().
    /// </summary>
    /// <typeparam name="T">The entity type. Must be registered with WithTable&lt;T&gt;().</typeparam>
    /// <returns>A table interface for entity operations.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the type was not registered.</exception>
    /// <example>
    /// var user = await cally.Table&lt;User&gt;().GetAsync(123);
    /// await cally.Table&lt;User&gt;().InsertAsync(newUser);
    /// </example>
    ICallyTable<T> Table<T>() where T : class;

    #endregion

    #region Diagnostics

    /// <summary>
    /// Gets the current health status of all Cally storage layers.
    /// Includes primary, fallback, and persistent fallback status.
    /// </summary>
    /// <returns>Health information for all storage layers.</returns>
    CallyHealth GetHealth();

    /// <summary>
    /// Gets statistics about cache usage and performance.
    /// Includes hit/miss ratios, entry counts, and memory usage.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Current cache statistics.</returns>
    Task<CallyStats> GetStatsAsync(CancellationToken ct = default);

    #endregion

    #region Distributed Locking

    /// <summary>
    /// Attempts to acquire a distributed lock for the specified key.
    /// Returns immediately with null if the lock is already held by another process.
    /// </summary>
    /// <remarks>
    /// WARNING: Cally uses locking internally for stampede protection in GetOrSetAsync operations.
    /// This method is exposed for custom synchronization scenarios where you need distributed coordination.
    /// 
    /// The lock will automatically expire after the specified duration to prevent deadlocks
    /// if the holding process crashes.
    /// </remarks>
    /// <param name="key">The key to lock. Will be prefixed with "lock:" internally.</param>
    /// <param name="expiry">Lock expiration time. Lock auto-releases after this duration.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A lock handle if acquired, null if the lock is already held.</returns>
    /// <example>
    /// await using var lockHandle = await cally.TryAcquireLockAsync("process-order:456", TimeSpan.FromMinutes(5));
    /// if (lockHandle is not null)
    /// {
    ///     await ProcessSomethingAsync(456);
    /// }
    /// else
    /// {
    ///     // Another instance is processing this order
    ///     logger.LogInformation("Order 456 is being processed by another instance");
    /// }
    /// </example>
    Task<ICallyLock?> TryAcquireLockAsync(string key, TimeSpan expiry, CancellationToken ct = default);

    /// <summary>
    /// Acquires a distributed lock for the specified key, waiting if necessary.
    /// Throws TimeoutException if the lock cannot be acquired within the timeout period.
    /// </summary>
    /// <remarks>
    /// WARNING: Cally uses locking internally for stampede protection in GetOrSetAsync operations.
    /// This method is exposed for custom synchronization scenarios where you need distributed coordination.
    /// 
    /// The method will retry with exponential backoff until the lock is acquired or timeout is reached.
    /// </remarks>
    /// <param name="key">The key to lock. Will be prefixed with "lock:" internally.</param>
    /// <param name="expiry">Lock expiration time. Lock auto-releases after this duration.</param>
    /// <param name="timeout">Maximum time to wait for lock acquisition.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A lock handle when acquired.</returns>
    /// <exception cref="TimeoutException">Thrown when the lock cannot be acquired within the timeout period.</exception>
    /// <example>
    /// try
    /// {
    ///     await using var lockHandle = await cally.AcquireLockAsync(
    ///         "critical-section", 
    ///         expiry: TimeSpan.FromMinutes(5),
    ///         timeout: TimeSpan.FromSeconds(30));
    ///     
    ///     await DoSomethingCriticalAsync();
    /// }
    /// catch (TimeoutException)
    /// {
    ///     logger.LogWarning("Could not acquire lock within 30 seconds");
    /// }
    /// </example>
    Task<ICallyLock> AcquireLockAsync(string key, TimeSpan expiry, TimeSpan timeout, CancellationToken ct = default);

    #endregion
}