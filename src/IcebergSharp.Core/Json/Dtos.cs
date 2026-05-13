using System.Text.Json.Serialization;
using IcebergSharp.Types;

namespace IcebergSharp.Json;

// DTOs mirror the Iceberg spec JSON 1:1 with snake_case naming. They exist
// purely as the source-gen target for System.Text.Json — the public domain
// types (TableMetadata, Schema, ...) are mapped on top.
//
// Nullability:
//   - Required-in-spec fields are non-nullable; the mapper throws if missing.
//   - Optional fields are nullable so we can distinguish "not present" from
//     "present with zero / empty".

internal sealed class TableMetadataDto
{
    [JsonPropertyName("format-version")] public int FormatVersion { get; set; }
    [JsonPropertyName("table-uuid")] public string? TableUuid { get; set; }
    [JsonPropertyName("location")] public string? Location { get; set; }
    [JsonPropertyName("last-sequence-number")] public long? LastSequenceNumber { get; set; }
    [JsonPropertyName("last-updated-ms")] public long LastUpdatedMs { get; set; }
    [JsonPropertyName("last-column-id")] public int LastColumnId { get; set; }

    // v1-only: a single "schema" object.
    [JsonPropertyName("schema")] public SchemaDto? Schema { get; set; }
    [JsonPropertyName("schemas")] public List<SchemaDto>? Schemas { get; set; }
    [JsonPropertyName("current-schema-id")] public int? CurrentSchemaId { get; set; }

    // v1-only: a single partition-spec array.
    [JsonPropertyName("partition-spec")] public List<PartitionFieldDto>? PartitionSpec { get; set; }
    [JsonPropertyName("partition-specs")] public List<PartitionSpecDto>? PartitionSpecs { get; set; }
    [JsonPropertyName("default-spec-id")] public int? DefaultSpecId { get; set; }
    [JsonPropertyName("last-partition-id")] public int? LastPartitionId { get; set; }

    [JsonPropertyName("sort-orders")] public List<SortOrderDto>? SortOrders { get; set; }
    [JsonPropertyName("default-sort-order-id")] public int? DefaultSortOrderId { get; set; }

    [JsonPropertyName("properties")] public Dictionary<string, string>? Properties { get; set; }

    [JsonPropertyName("current-snapshot-id")] public long? CurrentSnapshotId { get; set; }
    [JsonPropertyName("snapshots")] public List<SnapshotDto>? Snapshots { get; set; }
    [JsonPropertyName("snapshot-log")] public List<SnapshotLogEntryDto>? SnapshotLog { get; set; }
    [JsonPropertyName("metadata-log")] public List<MetadataLogEntryDto>? MetadataLog { get; set; }

    [JsonPropertyName("refs")] public Dictionary<string, SnapshotRefDto>? Refs { get; set; }
}

internal sealed class SchemaDto
{
    [JsonPropertyName("type")] public string? Type { get; set; }
    [JsonPropertyName("schema-id")] public int? SchemaId { get; set; }
    [JsonPropertyName("identifier-field-ids")] public List<int>? IdentifierFieldIds { get; set; }
    [JsonPropertyName("fields")] public List<NestedFieldDto>? Fields { get; set; }
}

internal sealed class NestedFieldDto
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    // We keep this non-nullable and therefore permissive: if a producer omits
    // the required flag, System.Text.Json leaves it at false so parsing can
    // continue and re-emit a canonical optional field.
    [JsonPropertyName("required")] public bool Required { get; set; }

    /// <summary>Either a primitive type string or a nested struct/list/map object.</summary>
    [JsonPropertyName("type")] public IcebergType? Type { get; set; }

    [JsonPropertyName("doc")] public string? Doc { get; set; }
    [JsonPropertyName("initial-default")] public string? InitialDefault { get; set; }
    [JsonPropertyName("write-default")] public string? WriteDefault { get; set; }
}

internal sealed class PartitionSpecDto
{
    [JsonPropertyName("spec-id")] public int SpecId { get; set; }
    [JsonPropertyName("fields")] public List<PartitionFieldDto>? Fields { get; set; }
}

internal sealed class PartitionFieldDto
{
    [JsonPropertyName("source-id")] public int SourceId { get; set; }
    [JsonPropertyName("field-id")] public int? FieldId { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("transform")] public string? Transform { get; set; }
}

internal sealed class SortOrderDto
{
    [JsonPropertyName("order-id")] public int OrderId { get; set; }
    [JsonPropertyName("fields")] public List<SortFieldDto>? Fields { get; set; }
}

internal sealed class SortFieldDto
{
    [JsonPropertyName("transform")] public string? Transform { get; set; }
    [JsonPropertyName("source-id")] public int SourceId { get; set; }
    [JsonPropertyName("direction")] public string? Direction { get; set; }
    [JsonPropertyName("null-order")] public string? NullOrder { get; set; }
}

internal sealed class SnapshotDto
{
    [JsonPropertyName("snapshot-id")] public long SnapshotId { get; set; }
    [JsonPropertyName("parent-snapshot-id")] public long? ParentSnapshotId { get; set; }
    [JsonPropertyName("sequence-number")] public long? SequenceNumber { get; set; }
    [JsonPropertyName("timestamp-ms")] public long TimestampMs { get; set; }
    [JsonPropertyName("manifest-list")] public string? ManifestList { get; set; }
    [JsonPropertyName("summary")] public Dictionary<string, string>? Summary { get; set; }
    [JsonPropertyName("schema-id")] public int? SchemaId { get; set; }
}

internal sealed class SnapshotLogEntryDto
{
    [JsonPropertyName("timestamp-ms")] public long TimestampMs { get; set; }
    [JsonPropertyName("snapshot-id")] public long SnapshotId { get; set; }
}

internal sealed class MetadataLogEntryDto
{
    [JsonPropertyName("timestamp-ms")] public long TimestampMs { get; set; }
    [JsonPropertyName("metadata-file")] public string? MetadataFile { get; set; }
}

internal sealed class SnapshotRefDto
{
    [JsonPropertyName("snapshot-id")] public long SnapshotId { get; set; }
    [JsonPropertyName("type")] public string? Type { get; set; }
    [JsonPropertyName("min-snapshots-to-keep")] public int? MinSnapshotsToKeep { get; set; }
    [JsonPropertyName("max-snapshot-age-ms")] public long? MaxSnapshotAgeMs { get; set; }
    [JsonPropertyName("max-ref-age-ms")] public long? MaxRefAgeMs { get; set; }
}
