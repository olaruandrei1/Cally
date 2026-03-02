namespace Cally.Domain.Attributes;

/// <summary>
/// Marks a property to be ignored during serialization.
/// Ignored properties are not stored in cache.
/// </summary>
/// <example>
/// public class User
/// {
///     [CallyKey]
///     public int Id { get; set; }
///     
///     public string Name { get; set; }
///     
///     [CallyIgnore]
///     public string? TempCalculation { get; set; }
/// }
/// </example>
[AttributeUsage(AttributeTargets.Property)]
public sealed class CallyIgnoreAttribute : Attribute { }