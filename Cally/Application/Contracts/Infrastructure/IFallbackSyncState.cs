namespace Cally.Application.Contracts.Infrastructure;

/// <summary>
/// Provides read-only access to fallback sync service state.
/// Used by ICally.GetHealth() to report sync status.
/// </summary>
public interface IFallbackSyncState
{
    /// <summary>
    /// Number of entries waiting to be synced from Fallback to Primary.
    /// </summary>
    int PendingCount { get; }

    /// <summary>
    /// Timestamp of the last successful sync operation.
    /// Null if no sync has occurred yet.
    /// </summary>
    DateTimeOffset? LastSyncAt { get; }

    /// <summary>
    /// Timestamp of the last failed sync attempt.
    /// Null if no failures have occurred.
    /// </summary>
    DateTimeOffset? LastSyncFailureAt { get; }

    /// <summary>
    /// Error message from the last failed sync attempt.
    /// Null if no failures have occurred.
    /// </summary>
    string? LastSyncError { get; }

    /// <summary>
    /// Number of entries synced in the last successful operation.
    /// </summary>
    int LastSyncCount { get; }

    /// <summary>
    /// Whether a sync operation is currently in progress.
    /// </summary>
    bool IsSyncing { get; }
}