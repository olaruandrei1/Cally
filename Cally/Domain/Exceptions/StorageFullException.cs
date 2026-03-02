using Cally.Domain.Enums;

namespace Cally.Domain.Exceptions;

/// <summary>
/// Thrown when storage capacity is exhausted and no persistent fallback is configured.
/// </summary>
public sealed class StorageFullException : CallyException
{
    /// <summary>
    /// The storage type that is full.
    /// </summary>
    public CallyStorage StorageType { get; }

    /// <summary>
    /// Current memory usage in bytes.
    /// </summary>
    public long CurrentUsageBytes { get; }

    /// <summary>
    /// Maximum memory limit in bytes.
    /// </summary>
    public long MaxLimitBytes { get; }

    /// <summary>
    /// Creates a new StorageFullException.
    /// </summary>
    /// <param name="storageType">The storage type that is full.</param>
    /// <param name="currentUsageBytes">Current memory usage in bytes.</param>
    /// <param name="maxLimitBytes">Maximum memory limit in bytes.</param>
    public StorageFullException(CallyStorage storageType, long currentUsageBytes, long maxLimitBytes)
        : base($"{storageType} storage is full. Current: {currentUsageBytes} bytes, Max: {maxLimitBytes} bytes. Configure a persistent fallback or increase memory limit.")
    {
        StorageType = storageType;
        CurrentUsageBytes = currentUsageBytes;
        MaxLimitBytes = maxLimitBytes;
    }
}