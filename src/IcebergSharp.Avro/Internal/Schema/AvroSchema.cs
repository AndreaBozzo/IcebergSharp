using System.Collections.ObjectModel;

namespace IcebergSharp.Avro.Internal.Schema;

/// <summary>
/// Avro primitive types Iceberg manifests actually use. <c>Null</c> only appears
/// as a branch of a <c>[null, T]</c> union — not on its own.
/// </summary>
internal enum AvroPrimitiveKind
{
    Null,
    Boolean,
    Int,
    Long,
    Float,
    Double,
    Bytes,
    String,
}

/// <summary>
/// Avro "logical types" that overlay a physical primitive with semantic meaning.
/// Only the ones Iceberg manifest schemas can carry on a partition column are
/// modelled — everything else is ignored at the schema-parser layer.
/// </summary>
internal enum AvroLogicalType
{
    None,
    Decimal,
    Date,
    TimeMillis,
    TimeMicros,
    TimestampMillis,
    TimestampMicros,
    Uuid,
}

internal abstract class AvroSchema
{
    public AvroLogicalType LogicalType { get; init; } = AvroLogicalType.None;

    /// <summary>Decimal precision (when <see cref="LogicalType"/> is <c>Decimal</c>).</summary>
    public int DecimalPrecision { get; init; }

    /// <summary>Decimal scale (when <see cref="LogicalType"/> is <c>Decimal</c>).</summary>
    public int DecimalScale { get; init; }
}

internal sealed class AvroPrimitive : AvroSchema
{
    public AvroPrimitiveKind Kind { get; }

    public AvroPrimitive(AvroPrimitiveKind kind) => Kind = kind;
}

internal sealed class AvroFixed : AvroSchema
{
    public string Name { get; }
    public int Size { get; }

    public AvroFixed(string name, int size)
    {
        Name = name;
        Size = size;
    }
}

internal sealed class AvroEnum : AvroSchema
{
    public string Name { get; }
    public IReadOnlyList<string> Symbols { get; }

    public AvroEnum(string name, IReadOnlyList<string> symbols)
    {
        Name = name;
        Symbols = new ReadOnlyCollection<string>([.. symbols]);
    }
}

internal sealed class AvroArray : AvroSchema
{
    public AvroSchema Items { get; }
    /// <summary>Iceberg field-id of the array element, when present.</summary>
    public int? ElementId { get; init; }

    public AvroArray(AvroSchema items) => Items = items;
}

internal sealed class AvroMap : AvroSchema
{
    public AvroSchema Values { get; }
    public int? KeyId { get; init; }
    public int? ValueId { get; init; }

    public AvroMap(AvroSchema values) => Values = values;
}

/// <summary>
/// Avro union. IcebergSharp.Avro only supports a two-branch union where exactly
/// one branch is <c>null</c> — i.e. <c>[null, T]</c> or <c>[T, null]</c>. The
/// parser rejects everything else.
/// </summary>
internal sealed class AvroUnion : AvroSchema
{
    public AvroSchema NonNull { get; }
    /// <summary>Zero-based index of the null branch in the encoded union.</summary>
    public int NullBranchIndex { get; }

    public AvroUnion(AvroSchema nonNull, int nullBranchIndex)
    {
        NonNull = nonNull;
        NullBranchIndex = nullBranchIndex;
    }

    /// <summary>Zero-based index of the non-null branch in the encoded union.</summary>
    public int NonNullBranchIndex => NullBranchIndex == 0 ? 1 : 0;
}

internal sealed class AvroRecord : AvroSchema
{
    public string Name { get; }
    public IReadOnlyList<AvroRecordField> Fields { get; }

    public AvroRecord(string name, IReadOnlyList<AvroRecordField> fields)
    {
        Name = name;
        Fields = new ReadOnlyCollection<AvroRecordField>([.. fields]);
    }
}

internal sealed class AvroRecordField
{
    public string Name { get; }
    public AvroSchema Schema { get; }
    /// <summary>Iceberg <c>field-id</c> JSON property — the stable key the decoder routes on.</summary>
    public int? FieldId { get; }

    public AvroRecordField(string name, AvroSchema schema, int? fieldId)
    {
        Name = name;
        Schema = schema;
        FieldId = fieldId;
    }
}
