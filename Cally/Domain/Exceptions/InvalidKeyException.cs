namespace Cally.Domain.Exceptions;

/// <summary>
/// Thrown when an entity does not have a valid key property configured.
/// </summary>
public sealed class InvalidKeyException : CallyException
{
    /// <summary>
    /// The entity type with invalid key configuration.
    /// </summary>
    public Type EntityType { get; }

    /// <summary>
    /// Creates a new InvalidKeyException.
    /// </summary>
    /// <param name="entityType">The entity type with invalid key configuration.</param>
    public InvalidKeyException(Type entityType)
        : base($"Entity '{entityType.Name}' does not have a valid key property. Add [CallyKey] attribute to a property or configure it using .WithTable<{entityType.Name}>(t => t.KeyProperty = ...).")
    => EntityType = entityType;
}