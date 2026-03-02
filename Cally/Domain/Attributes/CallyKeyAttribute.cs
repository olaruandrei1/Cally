namespace Cally.Domain.Attributes;

/// <summary>
/// Marks a property as the primary key for a Cally table.
/// Each entity must have exactly one property marked with this attribute.
/// </summary>
/// <example>
/// public class User
/// {
///     [CallyKey]
///     public int Id { get; set; }
///     
///     public string Name { get; set; }
/// }
/// </example>
[AttributeUsage(AttributeTargets.Property)]
public sealed class CallyKeyAttribute : Attribute { }