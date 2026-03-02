using Cally.Domain.Enums;

namespace Cally.Domain.Exceptions;

/// <summary>
/// Thrown when a connection to storage cannot be established.
/// </summary>
public sealed class ConnectionException : CallyException
{
    /// <summary>
    /// The storage type that failed to connect.
    /// </summary>
    public CallyStorage StorageType { get; }

    /// <summary>
    /// Creates a new ConnectionException.
    /// </summary>
    /// <param name="storageType">The storage type that failed to connect.</param>
    /// <param name="message">Error message.</param>
    public ConnectionException(CallyStorage storageType, string message) : base($"Failed to connect to {storageType}: {message}")
    => StorageType = storageType;
    

    /// <summary>
    /// Creates a new ConnectionException with inner exception.
    /// </summary>
    /// <param name="storageType">The storage type that failed to connect.</param>
    /// <param name="message">Error message.</param>
    /// <param name="innerException">The exception that caused this error.</param>
    public ConnectionException(CallyStorage storageType, string message, Exception innerException) : base($"Failed to connect to {storageType}: {message}", innerException)
    => StorageType = storageType;
}