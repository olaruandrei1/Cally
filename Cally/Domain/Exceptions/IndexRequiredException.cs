namespace Cally.Domain.Exceptions;

/// <summary>
/// Thrown when a query attempts to filter on a non-indexed property without IgnoreIndexRestriction().
/// </summary>
public sealed class IndexRequiredException : CallyException
{
    /// <summary>
    /// The entity type being queried.
    /// </summary>
    public Type EntityType { get; }

    /// <summary>
    /// The property name that requires an index.
    /// </summary>
    public string PropertyName { get; }

    /// <summary>
    /// Creates a new IndexRequiredException.
    /// </summary>
    /// <param name="entityType">The entity type being queried.</param>
    /// <param name="propertyName">The property name that requires an index.</param>
    public IndexRequiredException(Type entityType, string propertyName)
        : base($"Property '{propertyName}' on '{entityType.Name}' is not indexed. Add [CallyIndex] attribute or use .IgnoreIndexRestriction() for full table scan.")
    {
        EntityType = entityType;
        PropertyName = propertyName;
    }
}