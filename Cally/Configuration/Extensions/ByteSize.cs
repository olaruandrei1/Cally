namespace Cally.Configuration.Extensions;

/// <summary>
/// Represents a byte size with convenient factory methods.
/// </summary>
public readonly record struct ByteSize
{
    /// <summary>
    /// Size in bytes.
    /// </summary>
    public long Bytes { get; }

    /// <summary>
    /// Creates a ByteSize from bytes.
    /// </summary>
    public ByteSize(long bytes)
    => Bytes = bytes;
    

    /// <summary>
    /// Size in kilobytes.
    /// </summary>
    public double Kilobytes => Bytes / 1024.0;

    /// <summary>
    /// Size in megabytes.
    /// </summary>
    public double Megabytes => Bytes / (1024.0 * 1024.0);

    /// <summary>
    /// Size in gigabytes.
    /// </summary>
    public double Gigabytes => Bytes / (1024.0 * 1024.0 * 1024.0);

    /// <summary>
    /// Implicit conversion to long (bytes).
    /// </summary>
    public static implicit operator long(ByteSize size) => size.Bytes;

    /// <summary>
    /// Implicit conversion from long (bytes).
    /// </summary>
    public static implicit operator ByteSize(long bytes) => new(bytes);

    public override string ToString()
    => Bytes switch
    {
        >= 1024 * 1024 * 1024 => $"{Gigabytes:F2} GB",
        >= 1024 * 1024 => $"{Megabytes:F2} MB",
        >= 1024 => $"{Kilobytes:F2} KB",
        _ => $"{Bytes} bytes"
    };
}

/// <summary>
/// Extension methods for creating ByteSize from integers.
/// </summary>
public static class ByteSizeExtensions
{
    /// <summary>
    /// Creates a ByteSize from bytes.
    /// </summary>
    public static ByteSize Bytes(this int value) => new(value);

    /// <summary>
    /// Creates a ByteSize from bytes.
    /// </summary>
    public static ByteSize Bytes(this long value) => new(value);

    /// <summary>
    /// Creates a ByteSize from kilobytes.
    /// </summary>
    public static ByteSize Kilobytes(this int value) => new(value * 1024L);

    /// <summary>
    /// Creates a ByteSize from kilobytes.
    /// </summary>
    public static ByteSize Kilobytes(this long value) => new(value * 1024L);

    /// <summary>
    /// Creates a ByteSize from megabytes.
    /// </summary>
    public static ByteSize Megabytes(this int value) => new(value * 1024L * 1024L);

    /// <summary>
    /// Creates a ByteSize from megabytes.
    /// </summary>
    public static ByteSize Megabytes(this long value) => new(value * 1024L * 1024L);

    /// <summary>
    /// Creates a ByteSize from gigabytes.
    /// </summary>
    public static ByteSize Gigabytes(this int value) => new(value * 1024L * 1024L * 1024L);

    /// <summary>
    /// Creates a ByteSize from gigabytes.
    /// </summary>
    public static ByteSize Gigabytes(this long value) => new(value * 1024L * 1024L * 1024L);
}
