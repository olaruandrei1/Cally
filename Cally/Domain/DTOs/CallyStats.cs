namespace Cally.Domain.DTOs;

/// <summary>
/// Statistics about cache usage and performance.
/// </summary>
public sealed class CallyStats
{
    /// <summary>
    /// Total number of cache hits.
    /// </summary>
    public required long TotalHits { get; init; }

    /// <summary>
    /// Total number of cache misses.
    /// </summary>
    public required long TotalMisses { get; init; }

    /// <summary>
    /// Cache hit ratio (0.0 to 1.0).
    /// </summary>
    public double HitRatio => TotalHits + TotalMisses == 0 
        ? 0 
        : (double)TotalHits / (TotalHits + TotalMisses);

    /// <summary>
    /// Total number of entries currently in cache.
    /// </summary>
    public required long EntryCount { get; init; }

    /// <summary>
    /// Total memory used by cache in bytes.
    /// </summary>
    public required long MemoryUsedBytes { get; init; }

    /// <summary>
    /// Maximum memory available for cache in bytes.
    /// Null if no limit is configured.
    /// </summary>
    public long? MemoryMaxBytes { get; init; }

    /// <summary>
    /// Memory usage as percentage (0-100).
    /// Null if no limit is configured.
    /// </summary>
    public double? MemoryUsagePercent => MemoryMaxBytes.HasValue
        ? Math.Round((double)MemoryUsedBytes / MemoryMaxBytes.Value * 100, 2)
        : null;

    /// <summary>
    /// Number of entries evicted due to memory pressure.
    /// </summary>
    public required long EvictionCount { get; init; }

    /// <summary>
    /// Number of entries that expired naturally.
    /// </summary>
    public required long ExpiredCount { get; init; }

    /// <summary>
    /// Statistics per registered table.
    /// </summary>
    public IReadOnlyDictionary<string, CallyTableStats>? TableStats { get; init; }

    /// <summary>
    /// When statistics collection started.
    /// </summary>
    public required DateTimeOffset CollectionStartedAt { get; init; }

    /// <summary>
    /// Uptime since statistics collection started.
    /// </summary>
    public TimeSpan Uptime => DateTimeOffset.UtcNow - CollectionStartedAt;
}