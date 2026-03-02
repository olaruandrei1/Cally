namespace Cally.Domain.Enums;

/// <summary>
/// Defines how entries are evicted when memory limit is reached.
/// Applies to InMemory storage.
/// </summary>
public enum EvictionPolicy
{
    /// <summary>
    /// Evict least recently used entries first.
    /// Best for general-purpose caching.
    /// </summary>
    LeastRecentlyUsed,

    /// <summary>
    /// Evict least frequently used entries first.
    /// Best when access frequency matters more than recency.
    /// </summary>
    LeastFrequentlyUsed,

    /// <summary>
    /// Evict entries closest to expiration first.
    /// Best when TTL reflects importance.
    /// </summary>
    TimeToLive,

    /// <summary>
    /// Evict random entries.
    /// Fastest but least intelligent.
    /// </summary>
    Random
}