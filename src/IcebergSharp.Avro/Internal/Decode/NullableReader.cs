using IcebergSharp.Avro.Internal.Errors;
using IcebergSharp.Avro.Internal.Schema;

namespace IcebergSharp.Avro.Internal.Decode;

/// <summary>
/// Helpers for reading possibly-nullable Avro values. Each method peels off a
/// <c>[null, T]</c> union and dispatches on the carried type. When the encoded
/// branch is null the helper returns a sentinel (<c>null</c>, <c>0</c>,
/// <c>false</c>, or an empty array) so callers don't carry per-field null flags.
/// </summary>
internal static class NullableReader
{
    public static bool PeelNullable(ref BinaryDecoder decoder, ref AvroSchema schema)
    {
        if (schema is not AvroUnion u)
        {
            return false;
        }

        var branch = decoder.ReadUnionBranch();
        if (branch == u.NullBranchIndex)
        {
            return true;
        }

        if (branch != u.NonNullBranchIndex)
        {
            throw new AvroFormatException($"unexpected union branch {branch}");
        }

        schema = u.NonNull;
        return false;
    }

    public static string? ReadStringOrNull(ref BinaryDecoder decoder, AvroSchema schema)
    {
        if (PeelNullable(ref decoder, ref schema))
        {
            return null;
        }

        if (schema is AvroPrimitive { Kind: AvroPrimitiveKind.String })
        {
            return decoder.ReadString();
        }

        throw new AvroFormatException($"expected string schema, got {schema.GetType().Name}");
    }

    public static string ReadStringRequired(ref BinaryDecoder decoder, AvroSchema schema, string fieldName)
        => ReadStringOrNull(ref decoder, schema)
        ?? throw new AvroFormatException($"required string field '{fieldName}' is null");

    public static long? ReadLongOrNull(ref BinaryDecoder decoder, AvroSchema schema)
    {
        if (PeelNullable(ref decoder, ref schema))
        {
            return null;
        }

        return schema switch
        {
            AvroPrimitive { Kind: AvroPrimitiveKind.Long } => decoder.ReadLong(),
            AvroPrimitive { Kind: AvroPrimitiveKind.Int } => decoder.ReadInt(),
            _ => throw new AvroFormatException($"expected long/int schema, got {schema.GetType().Name}"),
        };
    }

    public static long ReadLongRequiredOrZero(ref BinaryDecoder decoder, AvroSchema schema)
        => ReadLongOrNull(ref decoder, schema) ?? 0L;

    public static int? ReadIntOrNull(ref BinaryDecoder decoder, AvroSchema schema)
    {
        if (PeelNullable(ref decoder, ref schema))
        {
            return null;
        }

        return schema switch
        {
            AvroPrimitive { Kind: AvroPrimitiveKind.Int } => decoder.ReadInt(),
            AvroPrimitive { Kind: AvroPrimitiveKind.Long } => ToInt32(decoder.ReadLong(), "int-compatible long"),
            _ => throw new AvroFormatException($"expected int schema, got {schema.GetType().Name}"),
        };
    }

    public static int ReadIntRequiredOrZero(ref BinaryDecoder decoder, AvroSchema schema)
        => ReadIntOrNull(ref decoder, schema) ?? 0;

    public static int ToInt32(long value, string fieldName)
    {
        if (value is < int.MinValue or > int.MaxValue)
        {
            throw new AvroFormatException($"{fieldName} value {value} is outside Int32 range");
        }

        return (int)value;
    }

    public static bool? ReadBoolOrNull(ref BinaryDecoder decoder, AvroSchema schema)
    {
        if (PeelNullable(ref decoder, ref schema))
        {
            return null;
        }

        if (schema is AvroPrimitive { Kind: AvroPrimitiveKind.Boolean })
        {
            return decoder.ReadBoolean();
        }

        throw new AvroFormatException($"expected boolean schema, got {schema.GetType().Name}");
    }

    public static byte[]? ReadBytesOrNull(ref BinaryDecoder decoder, AvroSchema schema)
    {
        if (PeelNullable(ref decoder, ref schema))
        {
            return null;
        }

        return schema switch
        {
            AvroPrimitive { Kind: AvroPrimitiveKind.Bytes } => decoder.ReadBytesSpan().ToArray(),
            AvroFixed f => decoder.ReadFixed(f.Size).ToArray(),
            _ => throw new AvroFormatException($"expected bytes/fixed schema, got {schema.GetType().Name}"),
        };
    }
}
