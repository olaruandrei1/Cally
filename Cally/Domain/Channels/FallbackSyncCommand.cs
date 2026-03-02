namespace Cally.Domain.Channels;

/// <summary>
/// Command sent through channel for fallback sync operations.
/// </summary>
public readonly record struct FallbackSyncCommand
{
    /// <summary>
    /// The cache key affected.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Type of operation.
    /// </summary>
    public required FallbackSyncOperation Operation { get; init; }

    /// <summary>
    /// When the command was created.
    /// </summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>
    /// The cached value bytes (for Set operations).
    /// </summary>
    public byte[]? Value { get; init; }

    /// <summary>
    /// Expiration time (for Set operations).
    /// </summary>
    public TimeSpan? Expiration { get; init; }
}

/// <summary>
/// Type of fallback sync operation.
/// </summary>
public enum FallbackSyncOperation
{
    /// <summary>
    /// Entry was written to fallback, needs sync to primary.
    /// </summary>
    Set,

    /// <summary>
    /// Entry was removed, remove from pending sync.
    /// </summary>
    Remove
}