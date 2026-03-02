namespace Cally.Domain.Enums;

/// <summary>
/// Overall health status for Cally.
/// </summary>
public enum CallyHealthStatus
{
    /// <summary>
    /// All systems are operational.
    /// </summary>
    Healthy,

    /// <summary>
    /// Operating in fallback mode, when primary is down but Fallback is working.
    /// </summary>
    Degraded,

    /// <summary>
    /// Both Primary and Fallback are experiencing issues.
    /// </summary>
    Unhealthy
}