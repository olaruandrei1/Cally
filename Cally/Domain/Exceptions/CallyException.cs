namespace Cally.Domain.Exceptions;

/// <summary>
/// Base exception for all Cally-related errors.
/// </summary>
public class CallyException : Exception
{
    /// <summary>
    /// Creates a new CallyException.
    /// </summary>
    public CallyException() { }

    /// <summary>
    /// Creates a new CallyException with a message.
    /// </summary>
    /// <param name="message">Error message.</param>
    public CallyException(string message) : base(message) { }

    /// <summary>
    /// Creates a new CallyException with a message and inner exception.
    /// </summary>
    /// <param name="message">Error message.</param>
    /// <param name="innerException">The exception that caused this error.</param>
    public CallyException(string message, Exception innerException) : base(message, innerException) { }
}