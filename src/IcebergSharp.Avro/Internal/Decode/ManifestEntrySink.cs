using IcebergSharp.Avro.Internal.Errors;
using IcebergSharp.Avro.Internal.Schema;
using IcebergSharp.Types;

namespace IcebergSharp.Avro.Internal.Decode;

/// <summary>
/// Decodes one <c>manifest_entry</c> Avro record into a <see cref="ManifestEntry"/>.
/// Reuses a pre-resolved partition-record schema across rows so we don't walk
/// the Avro tree per data file.
/// </summary>
internal sealed class ManifestEntrySink
{
    private readonly AvroRecord _entryRecord;
    private readonly AvroRecord _dataFileRecord;
    private readonly AvroRecord? _partitionRecord;
    private readonly string[] _partitionNames;
    private readonly IcebergType[] _partitionTypes;

    public ManifestEntrySink(AvroRecord entryRecord)
    {
        _entryRecord = entryRecord;
        _dataFileRecord = ResolveDataFileRecord(entryRecord);
        _partitionRecord = ResolvePartitionRecord(_dataFileRecord);
        if (_partitionRecord is not null)
        {
            (_partitionNames, _partitionTypes) = PartitionRecordSink.ResolveSchema(_partitionRecord);
        }
        else
        {
            _partitionNames = [];
            _partitionTypes = [];
        }
    }

    public ManifestEntry Decode(ref BinaryDecoder decoder)
    {
        ManifestEntryStatus status = ManifestEntryStatus.Existing;
        long? snapshotId = null;
        long? sequenceNumber = null;
        long? fileSequenceNumber = null;
        DataFile? dataFile = null;

        foreach (AvroRecordField field in _entryRecord.Fields)
        {
            switch (field.FieldId)
            {
                case IcebergFieldIds.Status:
                    status = (ManifestEntryStatus)NullableReader.ReadIntRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.EntrySnapshotId:
                    snapshotId = NullableReader.ReadLongOrNull(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.EntrySequenceNumber:
                    sequenceNumber = NullableReader.ReadLongOrNull(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.EntryFileSequenceNumber:
                    fileSequenceNumber = NullableReader.ReadLongOrNull(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DataFile:
                    dataFile = DecodeDataFile(ref decoder, field.Schema);
                    break;
                default:
                    ShapeDecoder.SkipValue(ref decoder, field.Schema);
                    break;
            }
        }

        if (dataFile is null)
        {
            throw new AvroFormatException("manifest_entry is missing data_file (field-id 2)");
        }

        return new ManifestEntry(status, snapshotId, sequenceNumber, fileSequenceNumber, dataFile);
    }

    private DataFile DecodeDataFile(ref BinaryDecoder decoder, AvroSchema dfSchema)
    {
        if (NullableReader.PeelNullable(ref decoder, ref dfSchema))
        {
            throw new AvroFormatException("data_file is null");
        }

        if (dfSchema is not AvroRecord rec)
        {
            throw new AvroFormatException("data_file must be a record");
        }

        DataFileContent content = DataFileContent.Data;
        string? filePath = null;
        string? fileFormat = null;
        PartitionValues partition = PartitionValues.Empty;
        long recordCount = 0;
        long fileSize = 0;
        Dictionary<int, long>? columnSizes = null;
        Dictionary<int, long>? valueCounts = null;
        Dictionary<int, long>? nullValueCounts = null;
        Dictionary<int, long>? nanValueCounts = null;
        Dictionary<int, ReadOnlyMemory<byte>>? lowerBounds = null;
        Dictionary<int, ReadOnlyMemory<byte>>? upperBounds = null;
        byte[]? keyMetadata = null;
        List<long>? splitOffsets = null;
        List<int>? equalityIds = null;
        int? sortOrderId = null;

        foreach (AvroRecordField field in rec.Fields)
        {
            switch (field.FieldId)
            {
                case IcebergFieldIds.DfContent:
                    content = (DataFileContent)NullableReader.ReadIntRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfFilePath:
                    filePath = NullableReader.ReadStringRequired(ref decoder, field.Schema, "file_path");
                    break;
                case IcebergFieldIds.DfFileFormat:
                    fileFormat = NullableReader.ReadStringRequired(ref decoder, field.Schema, "file_format");
                    break;
                case IcebergFieldIds.DfPartition:
                    partition = DecodePartition(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfRecordCount:
                    recordCount = NullableReader.ReadLongRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfFileSizeInBytes:
                    fileSize = NullableReader.ReadLongRequiredOrZero(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfBlockSizeInBytes:
                    // v1 only; not surfaced in the domain model.
                    _ = NullableReader.ReadLongOrNull(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfColumnSizes:
                    columnSizes = DecodeIntLongMap(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfValueCounts:
                    valueCounts = DecodeIntLongMap(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfNullValueCounts:
                    nullValueCounts = DecodeIntLongMap(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfNanValueCounts:
                    nanValueCounts = DecodeIntLongMap(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfLowerBounds:
                    lowerBounds = DecodeIntBytesMap(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfUpperBounds:
                    upperBounds = DecodeIntBytesMap(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfKeyMetadata:
                    keyMetadata = NullableReader.ReadBytesOrNull(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfSplitOffsets:
                    splitOffsets = DecodeLongArray(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfEqualityIds:
                    equalityIds = DecodeIntArray(ref decoder, field.Schema);
                    break;
                case IcebergFieldIds.DfSortOrderId:
                    sortOrderId = NullableReader.ReadIntOrNull(ref decoder, field.Schema);
                    break;
                default:
                    ShapeDecoder.SkipValue(ref decoder, field.Schema);
                    break;
            }
        }

        if (filePath is null || fileFormat is null)
        {
            throw new AvroFormatException("data_file record is missing file_path or file_format");
        }

        return new DataFile(
            content,
            filePath,
            fileFormat,
            partition,
            recordCount,
            fileSize,
            columnSizes,
            valueCounts,
            nullValueCounts,
            nanValueCounts,
            lowerBounds,
            upperBounds,
            keyMetadata ?? [],
            splitOffsets,
            equalityIds,
            sortOrderId);
    }

    private PartitionValues DecodePartition(ref BinaryDecoder decoder, AvroSchema schema)
    {
        if (NullableReader.PeelNullable(ref decoder, ref schema))
        {
            return PartitionValues.Empty;
        }

        if (schema is not AvroRecord rec)
        {
            throw new AvroFormatException($"partition field must be a record, got {schema.GetType().Name}");
        }

        if (_partitionRecord is null)
        {
            // Should not happen — we resolved it in the constructor — but recover defensively.
            ShapeDecoder.SkipValue(ref decoder, schema);
            return PartitionValues.Empty;
        }

        return PartitionRecordSink.Decode(ref decoder, rec, _partitionNames, _partitionTypes);
    }

    private static Dictionary<int, long>? DecodeIntLongMap(ref BinaryDecoder decoder, AvroSchema schema)
    {
        if (NullableReader.PeelNullable(ref decoder, ref schema))
        {
            return null;
        }

        // Iceberg encodes int-keyed maps as an Avro array of {key: int, value: T} records,
        // because Avro's native map only supports string keys.
        if (schema is not AvroArray arr || arr.Items is not AvroRecord entry)
        {
            throw new AvroFormatException($"expected int->long map (array<kv-record>), got {schema.GetType().Name}");
        }

        var result = new Dictionary<int, long>();
        while (true)
        {
            var count = decoder.ReadBlockCount();
            if (count == 0)
            {
                return result;
            }

            for (long i = 0; i < count; i++)
            {
                int? key = null;
                long? value = null;
                foreach (AvroRecordField f in entry.Fields)
                {
                    if (f.Name == "key")
                    {
                        key = NullableReader.ReadIntRequiredOrZero(ref decoder, f.Schema);
                    }
                    else if (f.Name == "value")
                    {
                        value = NullableReader.ReadLongRequiredOrZero(ref decoder, f.Schema);
                    }
                    else
                    {
                        ShapeDecoder.SkipValue(ref decoder, f.Schema);
                    }
                }

                if (key is null || value is null)
                {
                    throw new AvroFormatException("kv-record missing key or value");
                }

                result[key.Value] = value.Value;
            }
        }
    }

    private static Dictionary<int, ReadOnlyMemory<byte>>? DecodeIntBytesMap(ref BinaryDecoder decoder, AvroSchema schema)
    {
        if (NullableReader.PeelNullable(ref decoder, ref schema))
        {
            return null;
        }

        if (schema is not AvroArray arr || arr.Items is not AvroRecord entry)
        {
            throw new AvroFormatException($"expected int->bytes map (array<kv-record>), got {schema.GetType().Name}");
        }

        var result = new Dictionary<int, ReadOnlyMemory<byte>>();
        while (true)
        {
            var count = decoder.ReadBlockCount();
            if (count == 0)
            {
                return result;
            }

            for (long i = 0; i < count; i++)
            {
                int? key = null;
                byte[]? value = null;
                foreach (AvroRecordField f in entry.Fields)
                {
                    if (f.Name == "key")
                    {
                        key = NullableReader.ReadIntRequiredOrZero(ref decoder, f.Schema);
                    }
                    else if (f.Name == "value")
                    {
                        value = NullableReader.ReadBytesOrNull(ref decoder, f.Schema);
                    }
                    else
                    {
                        ShapeDecoder.SkipValue(ref decoder, f.Schema);
                    }
                }

                if (key is null)
                {
                    throw new AvroFormatException("kv-record missing key");
                }

                result[key.Value] = value is null ? ReadOnlyMemory<byte>.Empty : value;
            }
        }
    }

    private static List<long>? DecodeLongArray(ref BinaryDecoder decoder, AvroSchema schema)
    {
        if (NullableReader.PeelNullable(ref decoder, ref schema))
        {
            return null;
        }

        if (schema is not AvroArray arr)
        {
            throw new AvroFormatException($"expected array<long>, got {schema.GetType().Name}");
        }

        var result = new List<long>();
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
                result.Add(NullableReader.ReadLongRequiredOrZero(ref decoder, itemSchema));
            }
        }
    }

    private static List<int>? DecodeIntArray(ref BinaryDecoder decoder, AvroSchema schema)
    {
        if (NullableReader.PeelNullable(ref decoder, ref schema))
        {
            return null;
        }

        if (schema is not AvroArray arr)
        {
            throw new AvroFormatException($"expected array<int>, got {schema.GetType().Name}");
        }

        var result = new List<int>();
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
                result.Add(NullableReader.ReadIntRequiredOrZero(ref decoder, itemSchema));
            }
        }
    }

    private static AvroRecord ResolveDataFileRecord(AvroRecord entryRecord)
    {
        foreach (AvroRecordField f in entryRecord.Fields)
        {
            if (f.FieldId == IcebergFieldIds.DataFile)
            {
                AvroSchema s = f.Schema;
                if (s is AvroUnion u)
                {
                    s = u.NonNull;
                }

                if (s is AvroRecord r)
                {
                    return r;
                }
            }
        }

        throw new AvroFormatException("manifest_entry has no data_file record (field-id 2)");
    }

    private static AvroRecord? ResolvePartitionRecord(AvroRecord dataFileRecord)
    {
        foreach (AvroRecordField f in dataFileRecord.Fields)
        {
            if (f.FieldId == IcebergFieldIds.DfPartition)
            {
                AvroSchema s = f.Schema;
                if (s is AvroUnion u)
                {
                    s = u.NonNull;
                }

                if (s is AvroRecord r)
                {
                    return r;
                }
            }
        }

        return null;
    }
}
