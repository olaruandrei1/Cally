namespace Cally.Domain.Attributes;

/// <summary>
/// Marks a property as indexed for fast querying.
/// Indexed properties can be used in Where() clauses without IgnoreIndexRestriction().
/// </summary>
/// <remarks>
/// Indexes improve query performance but increase memory usage.
/// Only index properties that are frequently queried.
/// </remarks>
/// <example>
/// public class User
/// {
///     [CallyKey]
///     public int Id { get; set; }
///     
///     [CallyIndex]
///     public string Email { get; set; }
///     
///     [CallyIndex]
///     public bool IsActive { get; set; }
/// }
/// </example>
[AttributeUsage(AttributeTargets.Property)]
public sealed class CallyIndexAttribute : Attribute { }