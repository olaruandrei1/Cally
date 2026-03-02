namespace Cally.Domain.Entities;

/// <summary>
/// Represents an index entry mapping a property value to entity keys.
/// Used internally for fast lookups on indexed properties.
/// </summary>
/// <remarks>
/// Storage structure:
/// Key: "cally:idx:{TableName}:{PropertyName}:{PropertyValue}"
/// Value: Set of entity keys that have this property value
/// </remarks>
public readonly record struct IndexEntry
{
    /// <summary>
    /// The table name.
    /// </summary>
    public required string TableName { get; init; }

    /// <summary>
    /// The indexed property name.
    /// </summary>
    public required string PropertyName { get; init; }

    /// <summary>
    /// The property value (serialized as string).
    /// </summary>
    public required string PropertyValue { get; init; }

    /// <summary>
    /// Entity keys that have this property value.
    /// </summary>
    public required string[] EntityKeys { get; init; }

    /// <summary>
    /// Generates the storage key for this index entry.
    /// </summary>
    public string StorageKey => $"cally:idx:{TableName}:{PropertyName}:{PropertyValue}";
}