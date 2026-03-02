using Cally.Domain.Enums;

namespace Cally.Configuration.Options;

/// <summary>
/// Main configuration options for Cally.
/// </summary>
public sealed class CallyOptions
{
    /// <summary>
    /// Primary storage type. Default is Redis.
    /// </summary>
    public CallyStorage PrimaryStorage { get; set; } = CallyStorage.Redis;

    /// <summary>
    /// Fallback storage type. Default is InMemory.
    /// Automatically set to opposite of PrimaryStorage if not specified.
    /// </summary>
    public CallyStorage? FallbackStorage { get; set; }

    /// <summary>
    /// How often to retry syncing from Fallback to Primary.
    /// </summary>
    public RetryPeriod FallbackRetry { get; set; } = RetryPeriod.Minutes(5);

    /// <summary>
    /// Default expiration for cache entries.
    /// Null means no expiration.
    /// </summary>
    public TimeSpan? DefaultExpiration { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Lock expiry for stampede protection.
    /// </summary>
    public TimeSpan LockExpiry { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Lock timeout for stampede protection.
    /// </summary>
    public TimeSpan LockTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Key prefix for all cache entries.
    /// </summary>
    public string KeyPrefix { get; set; } = "cally";

    /// <summary>
    /// Channel capacity for fallback sync commands.
    /// </summary>
    public int SyncChannelCapacity { get; set; } = 10_000;

    /// <summary>
    /// Gets the effective fallback storage type.
    /// Returns opposite of primary if not explicitly set.
    /// </summary>
    internal CallyStorage EffectiveFallbackStorage
    => FallbackStorage ?? (PrimaryStorage == CallyStorage.Redis 
        ? CallyStorage.InMemory 
        : CallyStorage.Redis
    );
}

/// <summary>
/// Represents a retry period with fluent factory methods.
/// </summary>
public sealed class RetryPeriod
{
    /// <summary>
    /// The actual timespan value.
    /// </summary>
    public TimeSpan Value { get; }

    private RetryPeriod(TimeSpan value)
    => Value = value;

    /// <summary>
    /// Creates a retry period in seconds.
    /// </summary>
    public static RetryPeriod Seconds(int seconds) => new(TimeSpan.FromSeconds(seconds));

    /// <summary>
    /// Creates a retry period in minutes.
    /// </summary>
    public static RetryPeriod Minutes(int minutes) => new(TimeSpan.FromMinutes(minutes));

    /// <summary>
    /// Creates a retry period in hours.
    /// </summary>
    public static RetryPeriod Hours(int hours) => new(TimeSpan.FromHours(hours));

    /// <summary>
    /// Implicit conversion to TimeSpan.
    /// </summary>
    public static implicit operator TimeSpan(RetryPeriod period) => period.Value;
}