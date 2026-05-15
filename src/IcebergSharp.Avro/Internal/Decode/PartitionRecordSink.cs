using IcebergSharp.Avro.Internal.Schema;
using IcebergSharp.Types;

namespace IcebergSharp.Avro.Internal.Decode;

/// <summary>
/// Decodes a manifest's <c>data_file.partition</c> record into a
/// <see cref="PartitionValues"/> tuple, using the Avro record's own schema
/// (which the writer stamps with field-ids that match the
/// <c>partition-spec</c> metadata key).
/// </summary>
internal static class PartitionRecordSink
{
    /// <summary>Resolves the <see cref="PartitionValues"/> "template" — names and types — from the partition-record schema.</summary>
    public static (string[] Names, IcebergType[] Types) ResolveSchema(AvroRecord partitionRecord)
    {
        var names = new string[partitionRecord.Fields.Count];
        var types = new IcebergType[partitionRecord.Fields.Count];
        for (var i = 0; i < partitionRecord.Fields.Count; i++)
        {
            AvroRecordField f = partitionRecord.Fields[i];
            names[i] = f.Name;
            types[i] = AvroToIcebergType.Resolve(f.Schema);
        }

        return (names, types);
    }

    public static PartitionValues Decode(ref BinaryDecoder decoder, AvroRecord partitionRecord, string[] names, IcebergType[] types)
    {
        var values = new object?[partitionRecord.Fields.Count];
        for (var i = 0; i < partitionRecord.Fields.Count; i++)
        {
            values[i] = ShapeDecoder.DecodeValue(ref decoder, partitionRecord.Fields[i].Schema);
        }

        return new PartitionValues(names, types, values);
    }
}
