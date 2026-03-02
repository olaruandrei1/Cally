namespace Cally.Domain.Enums;

/// <summary>
/// Condition for SET operations.
/// </summary>
public enum SetCondition
{
    /// <summary>
    /// Always set the value.
    /// </summary>
    Always,

    /// <summary>
    /// Only set if key does not exist (NX).
    /// </summary>
    NotExists,

    /// <summary>
    /// Only set if key already exists (XX).
    /// </summary>
    Exists
}