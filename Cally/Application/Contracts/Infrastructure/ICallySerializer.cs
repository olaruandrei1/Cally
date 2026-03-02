namespace Cally.Application.Contracts.Infrastructure;

/// <summary>
/// Abstraction for cache value serialization.
/// Default implementation uses System.Text.Json.
/// </summary>
/// <remarks>
/// Currently Cally ships with JSON serialization only.
/// TODO: Implement support for MessagePack and Protobuf in future versions.
/// </remarks>
public interface ICallySerializer
{
    /// <summary>
    /// Serializes a value to bytes.
    /// </summary>
    /// <returns>Serialized bytes.</returns>
    byte[] Serialize<T>(T value);

    /// <summary>
    /// Deserializes bytes to a value.
    /// </summary>
    /// <returns>The deserialized value, or default if bytes are null/empty.</returns>
    T? Deserialize<T>(byte[]? bytes);

    /// <summary>
    /// Deserializes bytes to a value of the specified type.
    /// </summary>
    /// <returns>The deserialized value, or null if bytes are null/empty.</returns>
    object? Deserialize(byte[]? bytes, Type type);
}