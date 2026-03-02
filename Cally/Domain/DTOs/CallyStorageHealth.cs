using Cally.Domain.Enums;

namespace Cally.Domain.DTOs;

/// <summary>
/// Health details for a single storage layer.
/// </summary>
public sealed class CallyStorageHealth
{
    /// <summary>
    /// Current connection status.
    /// </summary>
    public required CallyStorageStatus Status { get; init; }

    /// <summary>
    /// Storage provider type.
    /// </summary>
    public required CallyStorage StorageType { get; init; }

    /// <summary>
    /// Last successful ping/health check response time.
    /// Null if never connected or health check not supported.
    /// </summary>
    public TimeSpan? LastPingTime { get; init; }

    /// <summary>
    /// Last error message if status is Failed or Degraded.
    /// </summary>
    public string? ErrorMessage { get; init; }

    /// <summary>
    /// When the storage was last successfully accessed.
    /// </summary>
    public DateTimeOffset? LastAccessAt { get; init; }
}
