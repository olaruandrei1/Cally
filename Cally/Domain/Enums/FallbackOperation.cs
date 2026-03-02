namespace Cally.Domain.Enums;

/// <summary>
/// Type of operation queued for sync.
/// </summary>
public enum FallbackOperation
{
    /// <summary>
    /// Set/update a cache entry.
    /// </summary>
    Set,

    /// <summary>
    /// Delete a cache entry.
    /// </summary>
    Delete,

    /// <summary>
    /// Invalidate entries by tag.
    /// </summary>
    InvalidateTag
}