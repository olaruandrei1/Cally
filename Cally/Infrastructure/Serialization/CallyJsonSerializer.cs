using System.Text.Json;
using System.Text.Json.Serialization;
using Cally.Application.Contracts.Infrastructure;

namespace Cally.Infrastructure.Serialization;

public sealed class CallyJsonSerializer : ICallySerializer
{
    private readonly JsonSerializerOptions _options;

    /// <summary>
    /// Creates a new CallyJsonSerializer with default options.
    /// </summary>
    public CallyJsonSerializer()
    => _options = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Creates a new CallyJsonSerializer with custom options.
    /// </summary>
    /// <param name="options">Custom JSON serializer options.</param>
    public CallyJsonSerializer(JsonSerializerOptions options)
    =>  _options = options ?? throw new ArgumentNullException(nameof(options));

    public byte[] Serialize<T>(T value)
    => JsonSerializer.SerializeToUtf8Bytes(value, _options);

    public T? Deserialize<T>(byte[]? bytes)
    {
        if (bytes is null || bytes.Length.Equals(0))
            return default;

        return JsonSerializer.Deserialize<T>(bytes, _options);
    }

    public object? Deserialize(byte[]? bytes, Type type)
    {
        if (bytes is null || bytes.Length.Equals(0))
            return null;

        return JsonSerializer.Deserialize(bytes, type, _options);
    }
}