namespace Cally.Domain.Exceptions;

/// <summary>
/// Thrown when a requested entity does not exist in a table.
/// </summary>
public sealed class EntityNotFoundException : CallyException
{
    /// <summary>
    /// The entity type.
    /// </summary>
    public Type EntityType { get; }

    /// <summary>
    /// The entity ID that was not found.
    /// </summary>
    public object EntityId { get; }

    /// <summary>
    /// Creates a new EntityNotFoundException.
    /// </summary>
    /// <param name="entityType">The entity type.</param>
    /// <param name="entityId">The entity ID that was not found.</param>
    public EntityNotFoundException(Type entityType, object entityId)
        : base($"Entity '{entityType.Name}' with ID '{entityId}' was not found.")
    {
        EntityType = entityType;
        EntityId = entityId;
    }
}