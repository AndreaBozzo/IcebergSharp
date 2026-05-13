using System.Text.Json.Serialization;

namespace IcebergSharp.Json;

[JsonSourceGenerationOptions(
    GenerationMode = JsonSourceGenerationMode.Default,
    PropertyNameCaseInsensitive = false,
    WriteIndented = false,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    Converters = new[] { typeof(IcebergTypeJsonConverter) })]
[JsonSerializable(typeof(TableMetadataDto))]
[JsonSerializable(typeof(SchemaDto))]
[JsonSerializable(typeof(NestedFieldDto))]
[JsonSerializable(typeof(PartitionSpecDto))]
[JsonSerializable(typeof(PartitionFieldDto))]
[JsonSerializable(typeof(SortOrderDto))]
[JsonSerializable(typeof(SortFieldDto))]
[JsonSerializable(typeof(SnapshotDto))]
[JsonSerializable(typeof(SnapshotLogEntryDto))]
[JsonSerializable(typeof(MetadataLogEntryDto))]
[JsonSerializable(typeof(SnapshotRefDto))]
internal sealed partial class IcebergJsonContext : JsonSerializerContext;
