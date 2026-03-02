using Cally.Configuration.Extensions;

namespace Cally.Configuration.Options;

/// <summary>
/// Configuration options for in-memory storage.
/// </summary>
public sealed class MemoryOptions
{
    /// <summary>
    /// Maximum memory size for cache.
    /// Null means unlimited.
    /// </summary>
    public ByteSize? MaxSize { get; set; }

    /// <summary>
    /// Policy for evicting entries when max size is reached.
    /// </summary>
    public Domain.Enums.EvictionPolicy EvictionPolicy { get; set; } = Domain.Enums.EvictionPolicy.LeastRecentlyUsed;

    /// <summary>
    /// How often to scan for and remove expired entries (in seconds).
    /// </summary>
    public int CleanupIntervalSeconds { get; set; } = 60;
}