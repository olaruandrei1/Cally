namespace Cally.Domain.Entities;

/// <summary>
/// Represents a cached entry with metadata.
/// Used internally to track expiration, tags, and other entry properties.
/// </summary>
public readonly record struct CacheEntry
{
    /// <summary>
    /// The cache key.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// The serialized value as bytes.
    /// </summary>
    public required byte[] Value { get; init; }

    /// <summary>
    /// When the entry was created.
    /// </summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>
    /// When the entry expires (absolute expiration).
    /// Null if no expiration.
    /// </summary>
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>
    /// Sliding expiration window.
    /// Null if not using sliding expiration.
    /// </summary>
    public TimeSpan? SlidingExpiration { get; init; }

    /// <summary>
    /// Tags associated with this entry.
    /// Null or empty if no tags.
    /// </summary>
    public string[]? Tags { get; init; }

    /// <summary>
    /// Size of the entry in bytes (for memory tracking).
    /// </summary>
    public long SizeBytes => Value.Length;

    /// <summary>
    /// Checks if the entry has expired.
    /// </summary>
    public bool IsExpired => ExpiresAt.HasValue && ExpiresAt.Value < DateTimeOffset.UtcNow;
}