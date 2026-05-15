using IcebergSharp.Avro.Internal.Errors;
using IcebergSharp.Avro.Internal.Schema;

namespace IcebergSharp.Avro.Internal.Decode;

/// <summary>
/// Decodes one <c>manifest_file</c> Avro record into a <see cref="ManifestFile"/>.
/// Field dispatch is by Iceberg <c>field-id</c> so the same code handles v1
/// (where rows-count fields are absent) and v2 (where they are required).
/// </summary>
internal static class ManifestFileSink
{
    public static ManifestFile Decode(ref BinaryDecoder decoder, AvroRecord record, int formatVersion)
    {
        string? manifestPath = null;
        long manifestLength = 0;
        var partitionSpecId = 0;
        ManifestContent content = ManifestContent.Data;
        long sequenceNumber = 0;
        long minSequenceNumber = 0;
        long addedSnapshotId = 0;
        var addedFilesCount = 0;
        var existingFilesCount = 0;
        var deletedFilesCount = 0;
        long addedRowsCount = 0;
        long existingRowsCount = 0;
        long deletedRowsCount = 0;
        List<FieldSummary>? partitions = null;
        byte[]? keyMetadata = null;

        foreach (AvroRecordField field in record.Fields)
        {
            switch (field.FieldId)
            {
                case IcebergFieldIds.ManifestPath:
                    manifestPath = NullableReader.ReadStringRequired(ref decoder, field.Schema, "manifest_path");
                    break;
                case IcebergFieldIds.ManifestLength:
                    manifestLength = NullableReader.ReadLongRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.PartitionSpecId:
                    partitionSpecId = NullableReader.ReadIntRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.Content:
                    content = (ManifestContent)NullableReader.ReadIntRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.SequenceNumber:
                    sequenceNumber = NullableReader.ReadLongRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.MinSequenceNumber:
                    minSequenceNumber = NullableReader.ReadLongRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.AddedSnapshotId:
                    addedSnapshotId = NullableReader.ReadLongRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.AddedFilesCount:
                    addedFilesCount = ReadIntCount(ref decoder, field.Schema, "added_data_files_count");
                    break;
                case IcebergFieldIds.ExistingFilesCount:
                    existingFilesCount = ReadIntCount(ref decoder, field.Schema, "existing_data_files_count");
                    break;
                case IcebergFieldIds.DeletedFilesCount:
                    deletedFilesCount = ReadIntCount(ref decoder, field.Schema, "deleted_data_files_count");
                    break;
                case IcebergFieldIds.AddedRowsCount:
                    addedRowsCount = NullableReader.ReadLongRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.ExistingRowsCount:
                    existingRowsCount = NullableReader.ReadLongRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DeletedRowsCount:
                    deletedRowsCount = NullableReader.ReadLongRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.Partitions:
                    partitions = DecodePartitions(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.KeyMetadataManifest:
                    keyMetadata = NullableReader.ReadBytesOrNull(ref decoder, field.Schema);
                    break;
                default:
                    ShapeDecoder.SkipValue(ref decoder, field.Schema);
                    break;
            }
        }

        if (manifestPath is null)
        {
            throw new AvroFormatException("manifest_file record is missing manifest_path (field-id 500)");
        }

        return new ManifestFile(
            manifestPath,
            manifestLength,
            partitionSpecId,
            content,
            sequenceNumber,
            minSequenceNumber,
            addedSnapshotId,
            addedFilesCount,
            existingFilesCount,
            deletedFilesCount,
            addedRowsCount,
            existingRowsCount,
            deletedRowsCount,
            partitions,
            keyMetadata ?? [],
            formatVersion);
    }

    private static List<FieldSummary> DecodePartitions(ref BinaryDecoder decoder, AvroSchema schema)
    {
        if (NullableReader.PeelNullable(ref decoder, ref schema))
        {
            return [];
        }

        if (schema is not AvroArray arr)
        {
            throw new AvroFormatException("partitions field must be array<field_summary>");
        }

        // Some writers wrap the field_summary record in [null, record] inside the array's items.
        _ = arr.Items switch
        {
            AvroRecord => true,
            AvroUnion { NonNull: AvroRecord } => true,
            _ => throw new AvroFormatException("partitions array element must be a field_summary record"),
        };

        var result = new List<FieldSummary>();
        while (true)
        {
            var count = decoder.ReadBlockCount();
            if (count == 0)
            {
                return result;
            }

            for (long i = 0; i < count; i++)
            {
                AvroSchema itemSchema = arr.Items;
                if (NullableReader.PeelNullable(ref decoder, ref itemSchema))
                {
                    throw new AvroFormatException("null field_summary in partitions array");
                }

                result.Add(DecodeFieldSummary(ref decoder, (AvroRecord)itemSchema));
            }
        }
    }

    private static int ReadIntCount(ref BinaryDecoder decoder, AvroSchema schema, string fieldName)
    {
        var value = NullableReader.ReadLongRequiredOrZero(ref decoder, schema);
        return NullableReader.ToInt32(value, fieldName);
    }

    private static FieldSummary DecodeFieldSummary(ref BinaryDecoder decoder, AvroRecord rec)
    {
        var containsNull = false;
        bool? containsNaN = null;
        byte[] lower = [];
        byte[] upper = [];

        foreach (AvroRecordField field in rec.Fields)
        {
            switch (field.FieldId)
            {
                case IcebergFieldIds.FsContainsNull:
                    containsNull = NullableReader.ReadBoolOrNull(ref decoder, field.Schema) ?? false;
                    break;
                case IcebergFieldIds.FsContainsNaN:
                    containsNaN = NullableReader.ReadBoolOrNull(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.FsLowerBound:
                    lower = NullableReader.ReadBytesOrNull(ref decoder, field.Schema) ?? [];
                    break;
                case IcebergFieldIds.FsUpperBound:
                    upper = NullableReader.ReadBytesOrNull(ref decoder, field.Schema) ?? [];
                    break;
                default:
                    ShapeDecoder.SkipValue(ref decoder, field.Schema);
                    break;
            }
        }

        return new FieldSummary(containsNull, containsNaN, lower, upper);
    }
}
