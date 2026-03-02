namespace Cally.Domain.DTOs;

/// <summary>
/// Statistics for a single registered table.
/// </summary>
public sealed class CallyTableStats
{
    /// <summary>
    /// Table name (type name).
    /// </summary>
    public required string TableName { get; init; }

    /// <summary>
    /// Number of entities in the table.
    /// </summary>
    public required int EntityCount { get; init; }

    /// <summary>
    /// Number of indexed properties.
    /// </summary>
    public required int IndexCount { get; init; }

    /// <summary>
    /// Memory used by this table in bytes.
    /// </summary>
    public required long MemoryUsedBytes { get; init; }
}