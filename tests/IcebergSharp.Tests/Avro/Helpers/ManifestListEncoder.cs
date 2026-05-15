namespace IcebergSharp.Tests.Avro.Helpers;

/// <summary>
/// Encodes a minimal v1 or v2 Iceberg manifest_list OCF on top of
/// <see cref="MiniAvroEncoder"/>. Keeps each schema below in lockstep with the
/// Iceberg spec — write a new helper here if your test needs a field this one
/// doesn't expose.
/// </summary>
internal static class ManifestListEncoder
{
    public const string V1Schema = """
    {
      "type": "record",
      "name": "manifest_file",
      "fields": [
        { "name": "manifest_path", "type": "string", "field-id": 500 },
        { "name": "manifest_length", "type": "long", "field-id": 501 },
        { "name": "partition_spec_id", "type": "int", "field-id": 502 },
        { "name": "added_snapshot_id", "type": ["null", "long"], "default": null, "field-id": 503 },
        { "name": "added_data_files_count", "type": ["null", "int"], "default": null, "field-id": 504 },
        { "name": "existing_data_files_count", "type": ["null", "int"], "default": null, "field-id": 505 },
        { "name": "deleted_data_files_count", "type": ["null", "int"], "default": null, "field-id": 506 }
      ]
    }
    """;

    public const string V2Schema = """
    {
      "type": "record",
      "name": "manifest_file",
      "fields": [
        { "name": "manifest_path", "type": "string", "field-id": 500 },
        { "name": "manifest_length", "type": "long", "field-id": 501 },
        { "name": "partition_spec_id", "type": "int", "field-id": 502 },
        { "name": "content", "type": "int", "field-id": 517 },
        { "name": "sequence_number", "type": "long", "field-id": 515 },
        { "name": "min_sequence_number", "type": "long", "field-id": 516 },
        { "name": "added_snapshot_id", "type": "long", "field-id": 503 },
        { "name": "added_data_files_count", "type": "int", "field-id": 504 },
        { "name": "existing_data_files_count", "type": "int", "field-id": 505 },
        { "name": "deleted_data_files_count", "type": "int", "field-id": 506 },
        { "name": "added_rows_count", "type": "long", "field-id": 512 },
        { "name": "existing_rows_count", "type": "long", "field-id": 513 },
        { "name": "deleted_rows_count", "type": "long", "field-id": 514 }
      ]
    }
    """;

    public sealed class V1Entry
    {
        public string ManifestPath { get; init; } = "";
        public long ManifestLength { get; init; }
        public int PartitionSpecId { get; init; }
        public long? AddedSnapshotId { get; init; }
        public int? AddedFilesCount { get; init; }
        public int? ExistingFilesCount { get; init; }
        public int? DeletedFilesCount { get; init; }
    }

    public sealed class V2Entry
    {
        public string ManifestPath { get; init; } = "";
        public long ManifestLength { get; init; }
        public int PartitionSpecId { get; init; }
        public int Content { get; init; }
        public long SequenceNumber { get; init; }
        public long MinSequenceNumber { get; init; }
        public long AddedSnapshotId { get; init; }
        public int AddedFilesCount { get; init; }
        public int ExistingFilesCount { get; init; }
        public int DeletedFilesCount { get; init; }
        public long AddedRowsCount { get; init; }
        public long ExistingRowsCount { get; init; }
        public long DeletedRowsCount { get; init; }
    }

    public static byte[] EncodeV1(IEnumerable<V1Entry> entries, string codec = "null")
    {
        using var enc = new MiniAvroEncoder(V1Schema, codec);
        foreach (V1Entry e in entries)
        {
            enc.StartRecord();
            enc.WriteString(e.ManifestPath);
            enc.WriteLong(e.ManifestLength);
            enc.WriteInt(e.PartitionSpecId);
            WriteNullableLong(enc, e.AddedSnapshotId);
            WriteNullableInt(enc, e.AddedFilesCount);
            WriteNullableInt(enc, e.ExistingFilesCount);
            WriteNullableInt(enc, e.DeletedFilesCount);
        }

        return enc.ToArray();
    }

    public static byte[] EncodeV2(IEnumerable<V2Entry> entries, string codec = "null")
    {
        using var enc = new MiniAvroEncoder(V2Schema, codec);
        foreach (V2Entry e in entries)
        {
            enc.StartRecord();
            enc.WriteString(e.ManifestPath);
            enc.WriteLong(e.ManifestLength);
            enc.WriteInt(e.PartitionSpecId);
            enc.WriteInt(e.Content);
            enc.WriteLong(e.SequenceNumber);
            enc.WriteLong(e.MinSequenceNumber);
            enc.WriteLong(e.AddedSnapshotId);
            enc.WriteInt(e.AddedFilesCount);
            enc.WriteInt(e.ExistingFilesCount);
            enc.WriteInt(e.DeletedFilesCount);
            enc.WriteLong(e.AddedRowsCount);
            enc.WriteLong(e.ExistingRowsCount);
            enc.WriteLong(e.DeletedRowsCount);
        }

        return enc.ToArray();
    }

    private static void WriteNullableLong(MiniAvroEncoder enc, long? value)
    {
        if (value is null)
        {
            enc.WriteUnionNull(0);
        }
        else
        {
            enc.WriteUnionNonNull(0);
            enc.WriteLong(value.Value);
        }
    }

    private static void WriteNullableInt(MiniAvroEncoder enc, int? value)
    {
        if (value is null)
        {
            enc.WriteUnionNull(0);
        }
        else
        {
            enc.WriteUnionNonNull(0);
            enc.WriteInt(value.Value);
        }
    }
}
