namespace Cally.Application.Contracts.Application;


/// <summary>
/// Builder for cache operations on a specific key.
/// Allows chaining configuration options before executing the operation.
/// </summary>
/// <typeparam name="T">Type of the cached value.</typeparam>
/// <example>
/// var user = await cally.Key&lt;User&gt;("user:123")
///     .WithExpiration(TimeSpan.FromHours(1))
///     .WithTags("users", "active")
///     .GetOrSetAsync(async () => await db.GetUserAsync(123));
/// </example>
public interface ICallyOperation<T>
{
    #region Configuration (Chainable)

    /// <summary>
    /// Sets a relative expiration time for the cache entry.
    /// Entry will expire after the specified duration from when it's set.
    /// </summary>
    /// <param name="expiration">Time until expiration.</param>
    /// <returns>The operation builder for chaining.</returns>
    ICallyOperation<T> WithExpiration(TimeSpan expiration);

    /// <summary>
    /// Sets an absolute expiration time for the cache entry.
    /// Entry will expire at the exact specified date/time.
    /// </summary>
    /// <param name="expiration">Exact expiration date/time.</param>
    /// <returns>The operation builder for chaining.</returns>
    ICallyOperation<T> WithAbsoluteExpiration(DateTimeOffset expiration);

    /// <summary>
    /// Sets a sliding expiration time for the cache entry.
    /// Expiration timer resets each time the entry is accessed.
    /// </summary>
    /// <param name="expiration">Sliding expiration window.</param>
    /// <returns>The operation builder for chaining.</returns>
    ICallyOperation<T> WithSlidingExpiration(TimeSpan expiration);

    /// <summary>
    /// Associates tags with the cache entry for bulk invalidation.
    /// </summary>
    /// <param name="tags">Tags to associate with the entry.</param>
    /// <returns>The operation builder for chaining.</returns>
    /// <example>
    /// await cally.Key&lt;User&gt;("user:123")
    ///     .WithTags("users", "premium", "active")
    ///     .SetAsync(user);
    /// 
    /// // Later: invalidate all premium users
    /// await cally.InvalidateTagAsync("premium");
    /// </example>
    ICallyOperation<T> WithTags(params string[] tags);

    /// <summary>
    /// Restricts the operation to primary storage only.
    /// Fallback storage will not be used, even if primary fails.
    /// Use with caution, data may be lost if primary is unavailable.
    /// </summary>
    /// <returns>The operation builder for chaining.</returns>
    ICallyOperation<T> OnlyInPrimary();

    /// <summary>
    /// Restricts the operation to fallback storage only.
    /// Primary storage will be skipped entirely.
    /// Useful for temporary data that shouldn't pollute main cache.
    /// </summary>
    /// <returns>The operation builder for chaining.</returns>
    ICallyOperation<T> OnlyInFallback();

    #endregion

    #region Get Operations

    /// <summary>
    /// Retrieves the value from cache.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The cached value, or default(T) if not found.</returns>
    Task<T?> GetAsync(CancellationToken ct = default);

    /// <summary>
    /// Retrieves the value from cache, or returns the specified default if not found.
    /// </summary>
    /// <param name="defaultValue">Value to return if key doesn't exist.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The cached value, or defaultValue if not found.</returns>
    Task<T> GetOrDefaultAsync(T defaultValue, CancellationToken ct = default);

    /// <summary>
    /// Retrieves the value from cache, or creates and caches it using the factory.
    /// Includes stampede protection - only one factory execution for concurrent requests.
    /// </summary>
    /// <param name="factory">Async factory function to create the value if not cached.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The cached or newly created value.</returns>
    /// <example>
    /// var user = await cally.Key&lt;User&gt;("user:123")
    ///     .WithExpiration(TimeSpan.FromHours(1))
    ///     .GetOrSetAsync(async () => await db.GetUserAsync(123));
    /// </example>
    Task<T> GetOrSetAsync(Func<Task<T>> factory, CancellationToken ct = default);

    /// <summary>
    /// Retrieves the value from cache, or creates and caches it using the synchronous factory.
    /// Includes stampede protection - only one factory execution for concurrent requests.
    /// </summary>
    /// <param name="factory">Factory function to create the value if not cached.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The cached or newly created value.</returns>
    Task<T> GetOrSetAsync(Func<T> factory, CancellationToken ct = default);

    /// <summary>
    /// Retrieves the value from cache, or throws if not found.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The cached value.</returns>
    /// <exception cref="KeyNotFoundException">Thrown when the key doesn't exist in cache.</exception>
    Task<T> GetOrThrowAsync(CancellationToken ct = default);

    #endregion

    #region Set Operations

    /// <summary>
    /// Stores the value in cache with configured options.
    /// </summary>
    /// <param name="value">The value to cache.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task SetAsync(T value, CancellationToken ct = default);

    /// <summary>
    /// Stores the value in cache only if the key doesn't already exist.
    /// </summary>
    /// <param name="value">The value to cache.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if the value was set, false if the key already existed.</returns>
    Task<bool> SetIfNotExistsAsync(T value, CancellationToken ct = default);

    /// <summary>
    /// Stores the value in cache only if the key already exists.
    /// </summary>
    /// <param name="value">The value to cache.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if the value was updated, false if the key didn't exist.</returns>
    Task<bool> SetIfExistsAsync(T value, CancellationToken ct = default);

    #endregion

    #region Other Operations

    /// <summary>
    /// Removes the value from cache.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if the key existed and was removed, false otherwise.</returns>
    Task<bool> RemoveAsync(CancellationToken ct = default);

    /// <summary>
    /// Checks if the key exists in cache.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if the key exists, false otherwise.</returns>
    Task<bool> ExistsAsync(CancellationToken ct = default);

    /// <summary>
    /// Refreshes the sliding expiration timer for the key.
    /// Has no effect if the key doesn't exist or doesn't have sliding expiration.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if the key was refreshed, false if it doesn't exist.</returns>
    Task<bool> RefreshAsync(CancellationToken ct = default);

    /// <summary>
    /// Gets the remaining time until the key expires.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Time until expiration, or null if key doesn't exist or has no expiration.</returns>
    Task<TimeSpan?> GetTimeToLiveAsync(CancellationToken ct = default);

    #endregion
}