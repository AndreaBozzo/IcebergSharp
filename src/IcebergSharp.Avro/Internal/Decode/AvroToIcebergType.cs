using IcebergSharp.Avro.Internal.Schema;
using IcebergSharp.Types;

namespace IcebergSharp.Avro.Internal.Decode;

/// <summary>
/// Maps an <see cref="AvroSchema"/> node back to the Iceberg type that produced
/// it. Only used for partition columns — the manifest's partition record has a
/// dynamic schema and Phase 4 wants <see cref="IcebergType"/>s on the boxed
/// partition values.
/// </summary>
internal static class AvroToIcebergType
{
    public static IcebergType Resolve(AvroSchema schema)
    {
        // Peel off a nullable union to get to the carrier.
        if (schema is AvroUnion u)
        {
            schema = u.NonNull;
        }

        return schema switch
        {
            AvroPrimitive p => ResolvePrimitive(p),
            AvroFixed f => ResolveFixed(f),
            _ => throw new NotSupportedException($"partition columns cannot have Avro schema kind {schema.GetType().Name}"),
        };
    }

    private static IcebergType ResolvePrimitive(AvroPrimitive p)
    {
        switch (p.LogicalType)
        {
            case AvroLogicalType.Date:
                return DateType.Instance;
            case AvroLogicalType.TimeMicros:
            case AvroLogicalType.TimeMillis:
                return TimeType.Instance;
            case AvroLogicalType.TimestampMicros:
                return TimestampTzType.Instance;
            case AvroLogicalType.TimestampMillis:
                return TimestampType.Instance;
            case AvroLogicalType.Uuid:
                return UuidType.Instance;
            case AvroLogicalType.Decimal:
                return new DecimalType(p.DecimalPrecision, p.DecimalScale);
        }

        return p.Kind switch
        {
            AvroPrimitiveKind.Boolean => BooleanType.Instance,
            AvroPrimitiveKind.Int => IntType.Instance,
            AvroPrimitiveKind.Long => LongType.Instance,
            AvroPrimitiveKind.Float => FloatType.Instance,
            AvroPrimitiveKind.Double => DoubleType.Instance,
            AvroPrimitiveKind.Bytes => BinaryType.Instance,
            AvroPrimitiveKind.String => StringType.Instance,
            _ => throw new NotSupportedException($"unsupported Avro primitive {p.Kind} for partition column"),
        };
    }

    private static IcebergType ResolveFixed(AvroFixed f)
    {
        if (f.LogicalType == AvroLogicalType.Decimal)
        {
            return new DecimalType(f.DecimalPrecision, f.DecimalScale);
        }

        if (f.LogicalType == AvroLogicalType.Uuid || f.Size == 16)
        {
            return UuidType.Instance;
        }

        return new FixedType(f.Size);
    }
}
