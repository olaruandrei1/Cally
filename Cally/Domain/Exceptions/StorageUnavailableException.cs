namespace Cally.Domain.Exceptions;

/// <summary>
/// Thrown when both primary and fallback storage are unavailable.
/// </summary>
public sealed class StorageUnavailableException : CallyException
{
    /// <summary>
    /// Error from primary storage.
    /// </summary>
    public string? PrimaryError { get; }

    /// <summary>
    /// Error from fallback storage.
    /// </summary>
    public string? FallbackError { get; }

    /// <summary>
    /// Creates a new StorageUnavailableException.
    /// </summary>
    /// <param name="primaryError">Error from primary storage.</param>
    /// <param name="fallbackError">Error from fallback storage.</param>
    public StorageUnavailableException(string? primaryError, string? fallbackError)
        : base("Both primary and fallback storage are unavailable.")
    {
        PrimaryError = primaryError;
        FallbackError = fallbackError;
    }

    /// <summary>
    /// Creates a new StorageUnavailableException with inner exception.
    /// </summary>
    /// <param name="primaryError">Error from primary storage.</param>
    /// <param name="fallbackError">Error from fallback storage.</param>
    /// <param name="innerException">The exception that caused this error.</param>
    public StorageUnavailableException(string? primaryError, string? fallbackError, Exception innerException)
        : base("Both primary and fallback storage are unavailable.", innerException)
    {
        PrimaryError = primaryError;
        FallbackError = fallbackError;
    }
}