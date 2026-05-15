using System.Globalization;

namespace IcebergSharp.Avro.Internal.Errors;

/// <summary>
/// Thrown when a stream does not conform to the slice of the Avro OCF spec
/// IcebergSharp.Avro implements (manifests + manifest lists). Carries optional
/// file-offset and contextual location to make failures locatable in real-world
/// manifests that can be hundreds of records long.
/// </summary>
/// <remarks>
/// We use a sibling of <see cref="InvalidDataException"/> rather than a subclass
/// because <see cref="InvalidDataException"/> is sealed. Catch this if you want
/// only Avro-format errors; otherwise <c>catch (Exception)</c> is fine.
/// </remarks>
internal sealed class AvroFormatException : Exception
{
    public long? FileOffset { get; }
    public string? Location { get; }

    public AvroFormatException(string message)
        : base(message)
    {
    }

    public AvroFormatException(string message, long fileOffset, string? location = null)
        : base(BuildMessage(message, fileOffset, location))
    {
        FileOffset = fileOffset;
        Location = location;
    }

    public AvroFormatException(string message, Exception inner)
        : base(message, inner)
    {
    }

    private static string BuildMessage(string message, long fileOffset, string? location)
    {
        var offsetStr = fileOffset.ToString(CultureInfo.InvariantCulture);
        return location is null
            ? $"{message} (offset {offsetStr})"
            : $"{message} (offset {offsetStr}, {location})";
    }
}
