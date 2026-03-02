namespace Cally.Domain.Attributes;

/// <summary>
/// Configures table-level settings for a Cally entity.
/// Optional - if not specified, the class name is used as table name.
/// </summary>
/// <example>
/// [CallyTable("users", DefaultExpirationMinutes = 60)]
/// public class User
/// {
///     [CallyKey]
///     public int Id { get; set; }
/// }
/// </example>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class CallyTableAttribute : Attribute
{
    /// <summary>
    /// Custom table name used for key prefixes.
    /// If not specified, the class name is used.
    /// </summary>
    public string? Name { get; }

    /// <summary>
    /// Default expiration time in minutes for entities in this table.
    /// Null means no expiration (or use global default).
    /// </summary>
    public int? DefaultExpirationMinutes { get; set; }

    /// <summary>
    /// Creates a new CallyTableAttribute with default settings.
    /// </summary>
    public CallyTableAttribute() { }

    /// <summary>
    /// Creates a new CallyTableAttribute with a custom table name.
    /// </summary>
    /// <param name="name">Custom table name for key prefixes.</param>
    public CallyTableAttribute(string name) => Name = name;
}