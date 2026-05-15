namespace IcebergSharp.Tests.Avro.Helpers;

/// <summary>
/// Encodes a minimal v1 / v2 Iceberg manifest OCF. The partition record is
/// always an empty struct (unpartitioned table) — partition-tuple decoding is
/// covered separately by tests that use a custom <see cref="MiniAvroEncoder"/>.
/// </summary>
internal static class ManifestEncoder
{
    public sealed class V1Entry
    {
        public int Status { get; init; }
        public long? SnapshotId { get; init; }
        public string FilePath { get; init; } = "";
        public string FileFormat { get; init; } = "PARQUET";
        public long RecordCount { get; init; }
        public long FileSizeInBytes { get; init; }
    }

    public sealed class V2Entry
    {
        public int Status { get; init; }
        public long? SnapshotId { get; init; }
        public long? SequenceNumber { get; init; }
        public long? FileSequenceNumber { get; init; }
        public int Content { get; init; }
        public string FilePath { get; init; } = "";
        public string FileFormat { get; init; } = "PARQUET";
        public long RecordCount { get; init; }
        public long FileSizeInBytes { get; init; }
        public Dictionary<int, long>? ColumnSizes { get; init; }
        public Dictionary<int, byte[]>? LowerBounds { get; init; }
        public Dictionary<int, byte[]>? UpperBounds { get; init; }
    }

    public const string V1Schema = """
    {
      "type": "record",
      "name": "manifest_entry",
      "fields": [
        { "name": "status", "type": "int", "field-id": 0 },
        { "name": "snapshot_id", "type": ["null","long"], "default": null, "field-id": 1 },
        { "name": "data_file", "field-id": 2, "type": {
            "type": "record",
            "name": "r102",
            "fields": [
              { "name": "file_path", "type": "string", "field-id": 100 },
              { "name": "file_format", "type": "string", "field-id": 101 },
              { "name": "partition", "type": { "type": "record", "name": "partition", "fields": [] }, "field-id": 102 },
              { "name": "record_count", "type": "long", "field-id": 103 },
              { "name": "file_size_in_bytes", "type": "long", "field-id": 104 },
              { "name": "block_size_in_bytes", "type": "long", "field-id": 105 }
            ]
        } }
      ]
    }
    """;

    public const string V2Schema = """
    {
      "type": "record",
      "name": "manifest_entry",
      "fields": [
        { "name": "status", "type": "int", "field-id": 0 },
        { "name": "snapshot_id", "type": ["null","long"], "default": null, "field-id": 1 },
        { "name": "sequence_number", "type": ["null","long"], "default": null, "field-id": 3 },
        { "name": "file_sequence_number", "type": ["null","long"], "default": null, "field-id": 4 },
        { "name": "data_file", "field-id": 2, "type": {
            "type": "record",
            "name": "r102",
            "fields": [
              { "name": "content", "type": "int", "field-id": 134 },
              { "name": "file_path", "type": "string", "field-id": 100 },
              { "name": "file_format", "type": "string", "field-id": 101 },
              { "name": "partition", "type": { "type": "record", "name": "partition", "fields": [] }, "field-id": 102 },
              { "name": "record_count", "type": "long", "field-id": 103 },
              { "name": "file_size_in_bytes", "type": "long", "field-id": 104 },
              { "name": "column_sizes", "type": ["null", {
                  "type":"array", "items": {
                    "type":"record", "name":"k108_v109", "fields":[
                      { "name":"key", "type":"int", "field-id": 117 },
                      { "name":"value", "type":"long", "field-id": 118 }
                    ]
                  }, "element-id": 119
              }], "default": null, "field-id": 108 },
              { "name": "lower_bounds", "type": ["null", {
                  "type":"array", "items": {
                    "type":"record", "name":"k126_v127", "fields":[
                      { "name":"key", "type":"int", "field-id": 126 },
                      { "name":"value", "type":"bytes", "field-id": 127 }
                    ]
                  }, "element-id": 138
              }], "default": null, "field-id": 125 },
              { "name": "upper_bounds", "type": ["null", {
                  "type":"array", "items": {
                    "type":"record", "name":"k129_v130", "fields":[
                      { "name":"key", "type":"int", "field-id": 129 },
                      { "name":"value", "type":"bytes", "field-id": 130 }
                    ]
                  }, "element-id": 139
              }], "default": null, "field-id": 128 }
            ]
        } }
      ]
    }
    """;

    public static byte[] EncodeV1(IEnumerable<V1Entry> entries, string codec = "null")
    {
        using var enc = new MiniAvroEncoder(V1Schema, codec, new Dictionary<string, byte[]>
        {
            ["format-version"] = "1"u8.ToArray(),
        });
        foreach (V1Entry e in entries)
        {
            enc.StartRecord();
            enc.WriteInt(e.Status);
            WriteNullableLong(enc, e.SnapshotId);
            // data_file
            enc.WriteString(e.FilePath);
            enc.WriteString(e.FileFormat);
            // partition: empty struct (no fields written)
            enc.WriteLong(e.RecordCount);
            enc.WriteLong(e.FileSizeInBytes);
            enc.WriteLong(0); // block_size_in_bytes (v1)
        }

        return enc.ToArray();
    }

    public static byte[] EncodeV2(IEnumerable<V2Entry> entries, string codec = "null")
    {
        using var enc = new MiniAvroEncoder(V2Schema, codec, new Dictionary<string, byte[]>
        {
            ["format-version"] = "2"u8.ToArray(),
        });
        foreach (V2Entry e in entries)
        {
            enc.StartRecord();
            enc.WriteInt(e.Status);
            WriteNullableLong(enc, e.SnapshotId);
            WriteNullableLong(enc, e.SequenceNumber);
            WriteNullableLong(enc, e.FileSequenceNumber);
            // data_file
            enc.WriteInt(e.Content);
            enc.WriteString(e.FilePath);
            enc.WriteString(e.FileFormat);
            // partition: empty struct
            enc.WriteLong(e.RecordCount);
            enc.WriteLong(e.FileSizeInBytes);
            WriteNullableIntLongMap(enc, e.ColumnSizes);
            WriteNullableIntBytesMap(enc, e.LowerBounds);
            WriteNullableIntBytesMap(enc, e.UpperBounds);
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

    private static void WriteNullableIntLongMap(MiniAvroEncoder enc, Dictionary<int, long>? map)
    {
        if (map is null)
        {
            enc.WriteUnionNull(0);
            return;
        }

        enc.WriteUnionNonNull(0);
        if (map.Count > 0)
        {
            enc.StartArrayBlock(map.Count);
            foreach (KeyValuePair<int, long> kv in map)
            {
                enc.WriteInt(kv.Key);
                enc.WriteLong(kv.Value);
            }
        }

        enc.EndArrayOrMap();
    }

    private static void WriteNullableIntBytesMap(MiniAvroEncoder enc, Dictionary<int, byte[]>? map)
    {
        if (map is null)
        {
            enc.WriteUnionNull(0);
            return;
        }

        enc.WriteUnionNonNull(0);
        if (map.Count > 0)
        {
            enc.StartArrayBlock(map.Count);
            foreach (KeyValuePair<int, byte[]> kv in map)
            {
                enc.WriteInt(kv.Key);
                enc.WriteBytes(kv.Value);
            }
        }

        enc.EndArrayOrMap();
    }

}
