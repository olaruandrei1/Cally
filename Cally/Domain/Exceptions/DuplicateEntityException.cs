namespace Cally.Domain.Exceptions;

/// <summary>
/// Thrown when attempting to insert an entity that already exists.
/// </summary>
public sealed class DuplicateEntityException : CallyException
{
    /// <summary>
    /// The entity type.
    /// </summary>
    public Type EntityType { get; }

    /// <summary>
    /// The entity ID that already exists.
    /// </summary>
    public object EntityId { get; }

    /// <summary>
    /// Creates a new DuplicateEntityException.
    /// </summary>
    /// <param name="entityType">The entity type.</param>
    /// <param name="entityId">The entity ID that already exists.</param>
    public DuplicateEntityException(Type entityType, object entityId)
        : base($"Entity '{entityType.Name}' with ID '{entityId}' already exists. Use UpsertAsync() to update existing entities.")
    {
        EntityType = entityType;
        EntityId = entityId;
    }
}