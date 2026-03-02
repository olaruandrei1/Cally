namespace Cally.Configuration.Options;

/// <summary>
/// Configuration options for Redis storage.
/// </summary>
public sealed class RedisOptions
{
    /// <summary>
    /// Redis connection string.
    /// Example: "localhost:6379" or "localhost:6379,password=secret,ssl=true"
    /// </summary>
    public string ConnectionString { get; set; } = "localhost:6379";

    /// <summary>
    /// Redis database number (0-15).
    /// </summary>
    public int Database { get; set; } = 0;

    /// <summary>
    /// Connection password (alternative to including in connection string).
    /// </summary>
    public string? Password { get; set; }

    /// <summary>
    /// Whether to use SSL/TLS.
    /// </summary>
    public bool UseSsl { get; set; } = false;

    /// <summary>
    /// Connection timeout.
    /// </summary>
    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Sync operation timeout.
    /// </summary>
    public TimeSpan SyncTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Number of times to retry on connection failure.
    /// </summary>
    public int ConnectRetry { get; set; } = 3;

    /// <summary>
    /// Instance name prefix for all keys.
    /// Useful when sharing Redis between multiple applications.
    /// </summary>
    public string? InstanceName { get; set; }

    /// <summary>
    /// Builds the full connection string including all options.
    /// </summary>
    internal string BuildConnectionString()
    {
        var parts = new List<string> { ConnectionString };

        if (!string.IsNullOrEmpty(Password) && !ConnectionString.Contains("password="))
            parts.Add($"password={Password}");

        if (UseSsl && !ConnectionString.Contains("ssl="))
            parts.Add("ssl=true");

        if (!ConnectionString.Contains("connectTimeout="))
            parts.Add($"connectTimeout={(int)ConnectTimeout.TotalMilliseconds}");

        if (!ConnectionString.Contains("syncTimeout="))
            parts.Add($"syncTimeout={(int)SyncTimeout.TotalMilliseconds}");

        if (!ConnectionString.Contains("connectRetry="))
            parts.Add($"connectRetry={ConnectRetry}");

        return string.Join(",", parts);
    }
}