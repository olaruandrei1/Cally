namespace Cally.Domain.Enums;

/// <summary>
/// Represents the connection status of a Redis client.
/// </summary>
public enum RedisConnectionStatus
{
    /// <summary>
    /// Client is not connected.
    /// </summary>
    Disconnected,

    /// <summary>
    /// Client is attempting to connect.
    /// </summary>
    Connecting,

    /// <summary>
    /// Client is connected and ready.
    /// </summary>
    Connected,

    /// <summary>
    /// Client is reconnecting after a connection loss.
    /// </summary>
    Reconnecting,

    /// <summary>
    /// Connection failed permanently.
    /// </summary>
    Failed
}