using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace IcebergSharp.Types;

/// <summary>
/// Parses the textual encoding of Iceberg primitive types — the form that appears
/// inline as the <c>"type"</c> value in schema JSON (e.g. <c>"int"</c>,
/// <c>"decimal(9, 2)"</c>, <c>"fixed[16]"</c>).
///
/// Nested types (struct/list/map) are encoded as JSON objects, not strings, and
/// are handled by the JSON converter.
/// </summary>
public static class IcebergTypeStrings
{
    /// <summary>
    /// Parse a primitive type string. Throws <see cref="FormatException"/> if the
    /// input is not a recognised Iceberg primitive type encoding.
    /// </summary>
    public static IcebergType ParsePrimitive(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (TryParsePrimitive(text, out IcebergType? type))
        {
            return type;
        }

        throw new FormatException($"unknown Iceberg primitive type string: '{text}'");
    }

    public static bool TryParsePrimitive(string text, [NotNullWhen(true), MaybeNullWhen(false)] out IcebergType? type)
    {
        ArgumentNullException.ThrowIfNull(text);

        ReadOnlySpan<char> span = text.AsSpan().Trim();
        switch (span)
        {
            case "boolean":
                type = BooleanType.Instance; return true;
            case "int":
                type = IntType.Instance; return true;
            case "long":
                type = LongType.Instance; return true;
            case "float":
                type = FloatType.Instance; return true;
            case "double":
                type = DoubleType.Instance; return true;
            case "date":
                type = DateType.Instance; return true;
            case "time":
                type = TimeType.Instance; return true;
            case "timestamp":
                type = TimestampType.Instance; return true;
            case "timestamptz":
                type = TimestampTzType.Instance; return true;
            case "string":
                type = StringType.Instance; return true;
            case "uuid":
                type = UuidType.Instance; return true;
            case "binary":
                type = BinaryType.Instance; return true;
        }

        if (TryParseDecimal(span, out DecimalType? dec))
        {
            type = dec;
            return true;
        }

        if (TryParseFixed(span, out FixedType? fix))
        {
            type = fix;
            return true;
        }

        type = null;
        return false;
    }

    private static bool TryParseDecimal(ReadOnlySpan<char> span, [NotNullWhen(true), MaybeNullWhen(false)] out DecimalType? type)
    {
        type = null;
        const string Prefix = "decimal(";
        if (!span.StartsWith(Prefix, StringComparison.Ordinal) || span[^1] != ')')
        {
            return false;
        }

        ReadOnlySpan<char> inner = span[Prefix.Length..^1];
        var commaIdx = inner.IndexOf(',');
        if (commaIdx < 0)
        {
            return false;
        }

        ReadOnlySpan<char> precSpan = inner[..commaIdx].Trim();
        ReadOnlySpan<char> scaleSpan = inner[(commaIdx + 1)..].Trim();

        if (!int.TryParse(precSpan, NumberStyles.Integer, CultureInfo.InvariantCulture, out var precision)
            || !int.TryParse(scaleSpan, NumberStyles.Integer, CultureInfo.InvariantCulture, out var scale))
        {
            return false;
        }

        try
        {
            type = new DecimalType(precision, scale);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    private static bool TryParseFixed(ReadOnlySpan<char> span, [NotNullWhen(true), MaybeNullWhen(false)] out FixedType? type)
    {
        type = null;
        const string Prefix = "fixed[";
        if (!span.StartsWith(Prefix, StringComparison.Ordinal) || span[^1] != ']')
        {
            return false;
        }

        ReadOnlySpan<char> inner = span[Prefix.Length..^1].Trim();
        if (!int.TryParse(inner, NumberStyles.Integer, CultureInfo.InvariantCulture, out var length) || length <= 0)
        {
            return false;
        }

        type = new FixedType(length);
        return true;
    }
}
