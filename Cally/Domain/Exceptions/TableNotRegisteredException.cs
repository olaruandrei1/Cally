namespace Cally.Domain.Exceptions;

/// <summary>
/// Thrown when attempting to access a table that was not registered during startup.
/// </summary>
public sealed class TableNotRegisteredException : CallyException
{
    /// <summary>
    /// The type that was not registered.
    /// </summary>
    public Type TableType { get; }

    /// <summary>
    /// Creates a new TableNotRegisteredException.
    /// </summary>
    /// <param name="tableType">The type that was not registered.</param>
    public TableNotRegisteredException(Type tableType)
        : base($"Table '{tableType.Name}' is not registered. Register it during startup using .WithTable<{tableType.Name}>().")
    => TableType = tableType;
}