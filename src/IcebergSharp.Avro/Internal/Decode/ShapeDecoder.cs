using System.Globalization;
using IcebergSharp.Avro.Internal.Errors;
using IcebergSharp.Avro.Internal.Schema;

namespace IcebergSharp.Avro.Internal.Decode;

/// <summary>
/// Schema-aware traversal helpers over a <see cref="BinaryDecoder"/>. The
/// manifest/manifest-list record decoders use these to skip values they do not
/// care about and to materialise typed values for the partition record (whose
/// shape is dynamic).
/// </summary>
internal static class ShapeDecoder
{
    /// <summary>
    /// Consumes the next value of the given schema from the decoder, discarding
    /// it. Used when a record field's field-id is not one the caller wires up.
    /// </summary>
    public static void SkipValue(ref BinaryDecoder decoder, AvroSchema schema)
    {
        switch (schema)
        {
            case AvroPrimitive p:
                SkipPrimitive(ref decoder, p);
                break;

            case AvroFixed f:
                _ = decoder.ReadFixed(f.Size);
                break;

            case AvroEnum:
                _ = decoder.ReadInt();
                break;

            case AvroUnion u:
                {
                    var branch = decoder.ReadUnionBranch();
                    if (branch == u.NullBranchIndex)
                    {
                        return;
                    }

                    if (branch != u.NonNullBranchIndex)
                    {
                        throw new AvroFormatException($"unexpected union branch {branch}");
                    }

                    SkipValue(ref decoder, u.NonNull);
                    break;
                }

            case AvroArray a:
                {
                    while (true)
                    {
                        var count = decoder.ReadBlockCount();
                        if (count == 0)
                        {
                            break;
                        }

                        for (long i = 0; i < count; i++)
                        {
                            SkipValue(ref decoder, a.Items);
                        }
                    }

                    break;
                }

            case AvroMap m:
                {
                    while (true)
                    {
                        var count = decoder.ReadBlockCount();
                        if (count == 0)
                        {
                            break;
                        }

                        for (long i = 0; i < count; i++)
                        {
                            _ = decoder.ReadString();
                            SkipValue(ref decoder, m.Values);
                        }
                    }

                    break;
                }

            case AvroRecord r:
                {
                    foreach (AvroRecordField f in r.Fields)
                    {
                        SkipValue(ref decoder, f.Schema);
                    }

                    break;
                }

            default:
                throw new AvroFormatException($"cannot skip unsupported schema kind {schema.GetType().Name}");
        }
    }

    private static void SkipPrimitive(ref BinaryDecoder decoder, AvroPrimitive p)
    {
        switch (p.Kind)
        {
            case AvroPrimitiveKind.Null: break;
            case AvroPrimitiveKind.Boolean: _ = decoder.ReadBoolean(); break;
            case AvroPrimitiveKind.Int: _ = decoder.ReadInt(); break;
            case AvroPrimitiveKind.Long: _ = decoder.ReadLong(); break;
            case AvroPrimitiveKind.Float: _ = decoder.ReadFloat(); break;
            case AvroPrimitiveKind.Double: _ = decoder.ReadDouble(); break;
            case AvroPrimitiveKind.Bytes: _ = decoder.ReadBytesSpan(); break;
            case AvroPrimitiveKind.String: _ = decoder.ReadBytesSpan(); break;
            default: throw new AvroFormatException($"cannot skip primitive {p.Kind}");
        }
    }

    /// <summary>
    /// Decodes a single value of the given schema as a CLR <see cref="object"/>.
    /// Used for partition column values; honours the logical type to produce
    /// <see cref="DateOnly"/>, <see cref="DateTime"/>, <see cref="Guid"/>, and
    /// <see cref="decimal"/> where appropriate.
    /// </summary>
    public static object? DecodeValue(ref BinaryDecoder decoder, AvroSchema schema)
    {
        if (schema is AvroUnion u)
        {
            var branch = decoder.ReadUnionBranch();
            if (branch == u.NullBranchIndex)
            {
                return null;
            }

            if (branch != u.NonNullBranchIndex)
            {
                throw new AvroFormatException($"unexpected union branch {branch}");
            }

            schema = u.NonNull;
        }

        return schema switch
        {
            AvroPrimitive p => DecodePrimitive(ref decoder, p),
            AvroFixed f => DecodeFixed(ref decoder, f),
            _ => throw new NotSupportedException($"unexpected partition-value schema kind {schema.GetType().Name}"),
        };
    }

    private static object DecodePrimitive(ref BinaryDecoder decoder, AvroPrimitive p)
    {
        switch (p.LogicalType)
        {
            case AvroLogicalType.Date:
                return DateOnly.FromDayNumber(_epochDayNumber + decoder.ReadInt());

            case AvroLogicalType.TimeMicros:
                {
                    var micros = decoder.ReadLong();
                    return TimeSpan.FromTicks(micros * 10);
                }

            case AvroLogicalType.TimeMillis:
                {
                    var millis = decoder.ReadInt();
                    return TimeSpan.FromMilliseconds(millis);
                }

            case AvroLogicalType.TimestampMicros:
                {
                    var micros = decoder.ReadLong();
                    return DateTime.UnixEpoch.AddTicks(micros * 10);
                }

            case AvroLogicalType.TimestampMillis:
                {
                    var millis = decoder.ReadLong();
                    return DateTime.UnixEpoch.AddMilliseconds(millis);
                }

            case AvroLogicalType.Uuid:
                {
                    var str = decoder.ReadString();
                    return Guid.Parse(str, CultureInfo.InvariantCulture);
                }

            case AvroLogicalType.Decimal:
                {
                    // Iceberg encodes decimals as variable-length big-endian two's complement bytes.
                    ReadOnlySpan<byte> bytes = decoder.ReadBytesSpan();
                    return DecodeDecimal(bytes, p.DecimalScale);
                }
        }

        return p.Kind switch
        {
            AvroPrimitiveKind.Boolean => decoder.ReadBoolean(),
            AvroPrimitiveKind.Int => decoder.ReadInt(),
            AvroPrimitiveKind.Long => decoder.ReadLong(),
            AvroPrimitiveKind.Float => decoder.ReadFloat(),
            AvroPrimitiveKind.Double => decoder.ReadDouble(),
            AvroPrimitiveKind.Bytes => decoder.ReadBytesSpan().ToArray(),
            AvroPrimitiveKind.String => decoder.ReadString(),
            _ => throw new AvroFormatException($"cannot decode primitive {p.Kind}"),
        };
    }

    private static object DecodeFixed(ref BinaryDecoder decoder, AvroFixed f)
    {
        ReadOnlySpan<byte> bytes = decoder.ReadFixed(f.Size);

        return f.LogicalType switch
        {
            AvroLogicalType.Decimal => DecodeDecimal(bytes, f.DecimalScale),
            AvroLogicalType.Uuid => DecodeUuidBytes(bytes),
            _ => bytes.ToArray(),
        };
    }

    private static decimal DecodeDecimal(ReadOnlySpan<byte> bytes, int scale)
    {
        if (bytes.IsEmpty)
        {
            return decimal.Zero;
        }

        // Two's complement big-endian → System.Numerics.BigInteger
        // (BigInteger expects little-endian, signed).
        Span<byte> le = stackalloc byte[bytes.Length];
        for (var i = 0; i < bytes.Length; i++)
        {
            le[i] = bytes[bytes.Length - 1 - i];
        }

        var bi = new System.Numerics.BigInteger(le, isUnsigned: false, isBigEndian: false);
        var pow = System.Numerics.BigInteger.Pow(10, scale);
        var quotient = System.Numerics.BigInteger.DivRem(bi, pow, out System.Numerics.BigInteger remainder);
        // Reconstruct the decimal value: quotient + remainder/10^scale. Loses precision beyond decimal range.
        var whole = (decimal)quotient;
        if (remainder.IsZero)
        {
            return whole;
        }

        var frac = (decimal)remainder / (decimal)pow;
        return whole + frac;
    }

    private static Guid DecodeUuidBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != 16)
        {
            throw new AvroFormatException($"UUID fixed must be 16 bytes, got {bytes.Length}");
        }

        // Iceberg uses RFC-4122 big-endian byte layout (same as Java UUID.toString()).
        Span<byte> shuffled = stackalloc byte[16];
        bytes.CopyTo(shuffled);
        // System.Guid byte layout for the first three fields is little-endian; swap.
        (shuffled[0], shuffled[3]) = (shuffled[3], shuffled[0]);
        (shuffled[1], shuffled[2]) = (shuffled[2], shuffled[1]);
        (shuffled[4], shuffled[5]) = (shuffled[5], shuffled[4]);
        (shuffled[6], shuffled[7]) = (shuffled[7], shuffled[6]);
        return new Guid(shuffled);
    }

    private static readonly int _epochDayNumber = new DateOnly(1970, 1, 1).DayNumber;
}
