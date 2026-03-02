namespace Cally.Domain.Enums;

/// <summary>
/// Defines the available storage providers for Cally.
/// </summary>
public enum CallyStorage
{
    /// <summary>
    /// Redis distributed cache storage.
    /// Recommended for production multi-instance deployments.
    /// </summary>
    Redis,

    /// <summary>
    /// In-memory storage using IMemoryCache.
    /// Recommended for single-instance or development scenarios.
    /// </summary>
    InMemory
}