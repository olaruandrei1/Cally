namespace Cally.Domain.DTOs;

/// <summary>
/// Result of a batch get operation.
/// </summary>
/// <typeparam name="T">The type of cached values.</typeparam>
public sealed class CallyBatch<T>
{
    /// <summary>
    /// Dictionary of found key-value pairs.
    /// </summary>
    public required IReadOnlyDictionary<string, T> Found { get; init; }

    /// <summary>
    /// Keys that were not found in cache.
    /// </summary>
    public required IReadOnlyList<string> Missing { get; init; }

    /// <summary>
    /// Total number of keys requested.
    /// </summary>
    public int TotalRequested => Found.Count + Missing.Count;

    /// <summary>
    /// Number of keys found.
    /// </summary>
    public int FoundCount => Found.Count;

    /// <summary>
    /// Number of keys missing.
    /// </summary>
    public int MissingCount => Missing.Count;

    /// <summary>
    /// Whether all requested keys were found.
    /// </summary>
    public bool AllFound => Missing.Count.Equals(0);

    /// <summary>
    /// Whether no keys were found.
    /// </summary>
    public bool NoneFound => Found.Count.Equals(0);

    /// <summary>
    /// Gets a value by key, or default if not found.
    /// </summary>
    /// <param name="key">The cache key.</param>
    /// <returns>The value, or default(T) if not found.</returns>
    public T? GetValueOrDefault(string key)
    => Found.TryGetValue(key, out var value) ? value : default;
}