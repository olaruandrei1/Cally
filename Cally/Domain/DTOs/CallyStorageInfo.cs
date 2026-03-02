namespace Cally.Domain.DTOs;

/// <summary>
/// Contains diagnostic information about storage usage.
/// </summary>
public sealed class CallyStorageInfo
{
    /// <summary>
    /// Total number of keys in storage.
    /// </summary>
    public required long KeyCount { get; init; }

    /// <summary>
    /// Memory currently used by storage (in bytes).
    /// </summary>
    public required long MemoryUsedBytes { get; init; }

    /// <summary>
    /// Maximum memory available for storage (in bytes).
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
    /// Storage provider type (e.g., "Redis", "InMemory").
    /// </summary>
    public required string ProviderType { get; init; }

    /// <summary>
    /// Whether storage is currently accepting writes.
    /// May be false if memory limit is reached.
    /// </summary>
    public required bool IsWritable { get; init; }

    /// <summary>
    /// Additional provider-specific information.
    /// </summary>
    public IDictionary<string, string>? Metadata { get; init; }
}