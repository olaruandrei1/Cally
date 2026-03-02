using Cally.Domain.Enums;

namespace Cally.Domain.Entities;

/// <summary>
/// Represents an entry queued for sync from Fallback to Primary storage.
/// Used by BackgroundService to track pending syncs.
/// </summary>
public readonly record struct FallbackQueueEntry
{
    /// <summary>
    /// The cache key to sync.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// The operation type that was performed.
    /// </summary>
    public required FallbackOperation Operation { get; init; }

    /// <summary>
    /// The serialized value (for Set operations).
    /// Null for Delete operations.
    /// </summary>
    public byte[]? Value { get; init; }

    /// <summary>
    /// Expiration to apply when syncing to Primary.
    /// </summary>
    public TimeSpan? Expiration { get; init; }

    /// <summary>
    /// Tags to apply when syncing to Primary.
    /// </summary>
    public string[]? Tags { get; init; }

    /// <summary>
    /// When the entry was queued.
    /// </summary>
    public required DateTimeOffset QueuedAt { get; init; }

    /// <summary>
    /// Number of sync attempts made.
    /// </summary>
    public int AttemptCount { get; init; }

    /// <summary>
    /// Last sync attempt error message.
    /// </summary>
    public string? LastError { get; init; }
}
