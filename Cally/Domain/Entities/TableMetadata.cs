namespace Cally.Domain.Entities;

/// <summary>
/// Metadata about a registered table.
/// Stored in cache to track table structure and statistics.
/// </summary>
public readonly record struct TableMetadata
{
    /// <summary>
    /// The table name (usually the entity type name).
    /// </summary>
    public required string TableName { get; init; }

    /// <summary>
    /// Full type name of the entity.
    /// </summary>
    public required string EntityTypeName { get; init; }

    /// <summary>
    /// Name of the key property.
    /// </summary>
    public required string KeyPropertyName { get; init; }

    /// <summary>
    /// Names of indexed properties.
    /// </summary>
    public required string[] IndexedProperties { get; init; }

    /// <summary>
    /// Default expiration for entities in this table.
    /// Null if using global default.
    /// </summary>
    public TimeSpan? DefaultExpiration { get; init; }

    /// <summary>
    /// Current count of entities in the table.
    /// </summary>
    public int EntityCount { get; init; }

    /// <summary>
    /// When the table was registered.
    /// </summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>
    /// When the table metadata was last updated.
    /// </summary>
    public DateTimeOffset? LastUpdatedAt { get; init; }
}
