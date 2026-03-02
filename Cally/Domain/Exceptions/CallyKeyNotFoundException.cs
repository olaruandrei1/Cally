namespace Cally.Domain.Exceptions;

/// <summary>
/// Thrown when a requested cache key or entity does not exist.
/// </summary>
public sealed class CallyKeyNotFoundException : CallyException
{
    /// <summary>
    /// The key that was not found.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Creates a new CallyKeyNotFoundException.
    /// </summary>
    /// <param name="key">The key that was not found.</param>
    public CallyKeyNotFoundException(string key) : base($"Key '{key}' was not found in cache.")
    => Key = key;
}