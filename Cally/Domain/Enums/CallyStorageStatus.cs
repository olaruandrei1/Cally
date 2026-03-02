namespace Cally.Domain.Enums;

/// <summary>
/// Represents the connection status of a storage provider.
/// </summary>
public enum CallyStorageStatus
{
    /// <summary>
    /// Storage is not connected.
    /// </summary>
    Disconnected,

    /// <summary>
    /// Storage is attempting to connect.
    /// </summary>
    Connecting,

    /// <summary>
    /// Storage is connected and healthy.
    /// </summary>
    Connected,

    /// <summary>
    /// Storage is connected but experiencing issues.
    /// </summary>
    Degraded,

    /// <summary>
    /// Storage connection failed.
    /// </summary>
    Failed
}