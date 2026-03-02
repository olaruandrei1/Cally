using Cally.Domain.Enums;

namespace Cally.Domain.DTOs;

/// <summary>
/// Health status information for all Cally storage layers.
/// </summary>
public sealed class CallyHealth
{
    /// <summary>
    /// Overall health status of Cally.
    /// Healthy only if Primary is healthy.
    /// </summary>
    public required CallyHealthStatus Status { get; init; }

    /// <summary>
    /// Primary storage health details.
    /// </summary>
    public required CallyStorageHealth Primary { get; init; }

    /// <summary>
    /// Fallback storage health details.
    /// </summary>
    public required CallyStorageHealth Fallback { get; init; }

    /// <summary>
    /// Number of entries waiting to be synced from Fallback to Primary.
    /// Zero when Primary is healthy and no sync is pending.
    /// </summary>
    public required int PendingSyncCount { get; init; }

    /// <summary>
    /// Timestamp of the last successful sync from Fallback to Primary.
    /// Null if no sync has occurred.
    /// </summary>
    public DateTimeOffset? LastSyncAt { get; init; }

    /// <summary>
    /// Timestamp of the last failed sync attempt.
    /// Null if no failures have occurred.
    /// </summary>
    public DateTimeOffset? LastSyncFailureAt { get; init; }

    /// <summary>
    /// Error message from the last sync failure.
    /// Null if no failures have occurred.
    /// </summary>
    public string? LastSyncError { get; init; }

    /// <summary>
    /// Whether Cally is currently operating in fallback mode.
    /// True when Primary is unavailable and Fallback is being used.
    /// </summary>
    public bool IsInFallbackMode => Primary.Status != CallyStorageStatus.Connected;
}
