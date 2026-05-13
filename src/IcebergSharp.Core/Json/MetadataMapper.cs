using System.Text.Json;
using IcebergSharp.Types;

namespace IcebergSharp.Json;

internal static class MetadataMapper
{
    public static TableMetadata ToDomain(TableMetadataDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        if (dto.FormatVersion is < 1 or > 2)
        {
            throw new JsonException($"unsupported format-version: {dto.FormatVersion}");
        }

        var tableUuid = Require(dto.TableUuid, "table-uuid");
        var location = Require(dto.Location, "location");

        (IReadOnlyList<Schema>? schemas, var currentSchemaId) = MapSchemas(dto);
        (IReadOnlyList<PartitionSpec>? specs, var defaultSpecId, var lastPartitionId) = MapPartitionSpecs(dto, schemas, currentSchemaId);
        (IReadOnlyList<SortOrder>? sortOrders, var defaultSortOrderId) = MapSortOrders(dto);
        Snapshot[] snapshots = dto.Snapshots?.Select(MapSnapshot).ToArray() ?? [];
        SnapshotLogEntry[] snapshotLog = dto.SnapshotLog?.Select(e => new SnapshotLogEntry(e.TimestampMs, e.SnapshotId)).ToArray() ?? [];
        MetadataLogEntry[] metadataLog = dto.MetadataLog?.Select(e => new MetadataLogEntry(e.TimestampMs, Require(e.MetadataFile, "metadata-log.metadata-file"))).ToArray() ?? [];
        Dictionary<string, SnapshotRef> refs = dto.Refs?.ToDictionary(
                kv => kv.Key,
                kv => new SnapshotRef(
                    kv.Value.SnapshotId,
                    Require(kv.Value.Type, $"refs.{kv.Key}.type"),
                    kv.Value.MinSnapshotsToKeep,
                    kv.Value.MaxSnapshotAgeMs,
                    kv.Value.MaxRefAgeMs),
                StringComparer.Ordinal)
            ?? new Dictionary<string, SnapshotRef>(0, StringComparer.Ordinal);

        var lastSeq = dto.LastSequenceNumber ?? 0L;

        return new TableMetadata(
            dto.FormatVersion,
            tableUuid,
            location,
            lastSeq,
            dto.LastUpdatedMs,
            dto.LastColumnId,
            currentSchemaId,
            schemas,
            defaultSpecId,
            specs,
            lastPartitionId,
            defaultSortOrderId,
            sortOrders,
            dto.Properties,
            dto.CurrentSnapshotId,
            snapshots,
            snapshotLog,
            metadataLog,
            refs);
    }

    private static (IReadOnlyList<Schema> Schemas, int CurrentSchemaId) MapSchemas(TableMetadataDto dto)
    {
        if (dto.Schemas is { Count: > 0 })
        {
            Schema[] schemas = [.. dto.Schemas.Select(MapSchema)];
            var currentId = dto.CurrentSchemaId ?? schemas[0].SchemaId;
            return (schemas, currentId);
        }

        if (dto.Schema is not null)
        {
            // v1 fallback: a single inline "schema" object.
            Schema single = MapSchema(dto.Schema);
            return (new[] { single }, single.SchemaId);
        }

        throw new JsonException("metadata is missing both 'schemas' and 'schema'");
    }

    private static Schema MapSchema(SchemaDto dto)
    {
        if (dto.Fields is null)
        {
            throw new JsonException("schema is missing 'fields'");
        }

        NestedField[] fields = [.. dto.Fields.Select(MapField)];
        return new Schema(dto.SchemaId ?? 0, new StructType(fields), dto.IdentifierFieldIds);
    }

    private static NestedField MapField(NestedFieldDto dto)
    {
        if (dto.Type is null)
        {
            throw new JsonException($"field {dto.Id} ('{dto.Name}') has no type");
        }

        return new NestedField(
            dto.Id,
            Require(dto.Name, $"field {dto.Id}.name"),
            dto.Required,
            dto.Type,
            dto.Doc,
            dto.InitialDefault,
            dto.WriteDefault);
    }

    private static (IReadOnlyList<PartitionSpec> Specs, int DefaultSpecId, int LastPartitionId) MapPartitionSpecs(
        TableMetadataDto dto,
        IReadOnlyList<Schema> schemas,
        int currentSchemaId)
    {
        if (dto.PartitionSpecs is { Count: > 0 })
        {
            PartitionSpec[] specs = [.. dto.PartitionSpecs.Select(s => new PartitionSpec(s.SpecId, (s.Fields ?? []).Select((f, idx) => MapPartitionField(f, s.SpecId, idx, schemas, currentSchemaId))))];
            var defaultId = dto.DefaultSpecId ?? specs[0].SpecId;
            var lastPartId = dto.LastPartitionId ?? InferLastPartitionId(specs);
            return (specs, defaultId, lastPartId);
        }

        if (dto.PartitionSpec is not null)
        {
            // v1 fallback: a single flat partition-spec array, implicitly spec-id 0.
            PartitionField[] fields = [.. dto.PartitionSpec.Select((f, idx) => MapPartitionField(f, 0, idx, schemas, currentSchemaId))];
            var spec = new PartitionSpec(0, fields);
            var lastPartId = dto.LastPartitionId ?? InferLastPartitionId([spec]);
            return (new[] { spec }, dto.DefaultSpecId ?? 0, lastPartId);
        }

        // No partitioning at all — synthesise an empty default spec.
        var empty = new PartitionSpec(0, []);
        return (new[] { empty }, 0, dto.LastPartitionId ?? 999);
    }

    private static int InferLastPartitionId(IReadOnlyList<PartitionSpec> specs)
    {
        // Iceberg uses 1000 as the starting partition field id; if a v1 metadata
        // omits last-partition-id we default to 999 (one below the first id).
        var max = 999;
        foreach (PartitionSpec s in specs)
        {
            foreach (PartitionField f in s.Fields)
            {
                if (f.FieldId > max)
                {
                    max = f.FieldId;
                }
            }
        }

        return max;
    }

    private static PartitionField MapPartitionField(PartitionFieldDto dto, int specId, int index, IReadOnlyList<Schema> schemas, int currentSchemaId)
    {
        _ = specId;
        _ = schemas;
        _ = currentSchemaId;

        // v1 metadata frequently omits field-id; the spec says it's assigned starting
        // at 1000 in order. We mirror that here.
        var fieldId = dto.FieldId ?? 1000 + index;
        return new PartitionField(
            dto.SourceId,
            fieldId,
            Require(dto.Name, "partition-field.name"),
            new PartitionTransform(Require(dto.Transform, "partition-field.transform")));
    }

    private static (IReadOnlyList<SortOrder> Orders, int DefaultSortOrderId) MapSortOrders(TableMetadataDto dto)
    {
        if (dto.SortOrders is { Count: > 0 })
        {
            SortOrder[] orders = [.. dto.SortOrders.Select(MapSortOrder)];
            return (orders, dto.DefaultSortOrderId ?? orders[0].OrderId);
        }

        // Default unsorted order has id 0.
        var defaultUnsorted = new SortOrder(0, []);
        return (new[] { defaultUnsorted }, dto.DefaultSortOrderId ?? 0);
    }

    private static SortOrder MapSortOrder(SortOrderDto dto)
    {
        SortField[] fields = [.. (dto.Fields ?? []).Select(MapSortField)];
        return new SortOrder(dto.OrderId, fields);
    }

    private static SortField MapSortField(SortFieldDto dto)
    {
        SortDirection direction = dto.Direction switch
        {
            "asc" or null => SortDirection.Ascending,
            "desc" => SortDirection.Descending,
            _ => throw new JsonException($"unknown sort direction '{dto.Direction}'"),
        };
        NullOrder nullOrder = dto.NullOrder switch
        {
            "nulls-first" or null => NullOrder.NullsFirst,
            "nulls-last" => NullOrder.NullsLast,
            _ => throw new JsonException($"unknown null-order '{dto.NullOrder}'"),
        };
        return new SortField(new PartitionTransform(Require(dto.Transform, "sort-field.transform")), dto.SourceId, direction, nullOrder);
    }

    private static Snapshot MapSnapshot(SnapshotDto dto)
    {
        return new Snapshot(
            dto.SnapshotId,
            dto.ParentSnapshotId,
            dto.SequenceNumber ?? 0L,
            dto.TimestampMs,
            Require(dto.ManifestList, $"snapshot {dto.SnapshotId}.manifest-list"),
            dto.Summary,
            dto.SchemaId);
    }

    public static TableMetadataDto ToDto(TableMetadata md)
    {
        return new TableMetadataDto
        {
            FormatVersion = md.FormatVersion,
            TableUuid = md.TableUuid,
            Location = md.Location,
            LastSequenceNumber = md.LastSequenceNumber,
            LastUpdatedMs = md.LastUpdatedMs,
            LastColumnId = md.LastColumnId,
            CurrentSchemaId = md.CurrentSchemaId,
            Schemas = [.. md.Schemas.Select(ToDto)],
            DefaultSpecId = md.DefaultSpecId,
            PartitionSpecs = [.. md.PartitionSpecs.Select(ToDto)],
            LastPartitionId = md.LastPartitionId,
            DefaultSortOrderId = md.DefaultSortOrderId,
            SortOrders = [.. md.SortOrders.Select(ToDto)],
            Properties = md.Properties.Count == 0 ? null : new Dictionary<string, string>(md.Properties, StringComparer.Ordinal),
            CurrentSnapshotId = md.CurrentSnapshotId,
            Snapshots = md.Snapshots.Count == 0 ? null : [.. md.Snapshots.Select(ToDto)],
            SnapshotLog = md.SnapshotLog.Count == 0 ? null : [.. md.SnapshotLog.Select(e => new SnapshotLogEntryDto { TimestampMs = e.TimestampMs, SnapshotId = e.SnapshotId })],
            MetadataLog = md.MetadataLog.Count == 0 ? null : [.. md.MetadataLog.Select(e => new MetadataLogEntryDto { TimestampMs = e.TimestampMs, MetadataFile = e.MetadataFile })],
            Refs = md.Refs.Count == 0 ? null : md.Refs.ToDictionary(
                kv => kv.Key,
                kv => new SnapshotRefDto
                {
                    SnapshotId = kv.Value.SnapshotId,
                    Type = kv.Value.Type,
                    MinSnapshotsToKeep = kv.Value.MinSnapshotsToKeep,
                    MaxSnapshotAgeMs = kv.Value.MaxSnapshotAgeMs,
                    MaxRefAgeMs = kv.Value.MaxRefAgeMs,
                },
                StringComparer.Ordinal),
        };
    }

    private static SchemaDto ToDto(Schema s) => new()
    {
        Type = "struct",
        SchemaId = s.SchemaId,
        IdentifierFieldIds = s.IdentifierFieldIds.Count == 0 ? null : [.. s.IdentifierFieldIds],
        Fields = [.. s.Fields.Select(ToDto)],
    };

    private static NestedFieldDto ToDto(NestedField f) => new()
    {
        Id = f.Id,
        Name = f.Name,
        Required = f.Required,
        Type = f.Type,
        Doc = f.Doc,
        InitialDefault = f.InitialDefault,
        WriteDefault = f.WriteDefault,
    };

    private static PartitionSpecDto ToDto(PartitionSpec s) => new()
    {
        SpecId = s.SpecId,
        Fields = [.. s.Fields.Select(ToDto)],
    };

    private static PartitionFieldDto ToDto(PartitionField f) => new()
    {
        SourceId = f.SourceId,
        FieldId = f.FieldId,
        Name = f.Name,
        Transform = f.Transform.Spec,
    };

    private static SortOrderDto ToDto(SortOrder o) => new()
    {
        OrderId = o.OrderId,
        Fields = [.. o.Fields.Select(ToDto)],
    };

    private static SortFieldDto ToDto(SortField f) => new()
    {
        Transform = f.Transform.Spec,
        SourceId = f.SourceId,
        Direction = f.Direction == SortDirection.Ascending ? "asc" : "desc",
        NullOrder = f.NullOrder == NullOrder.NullsFirst ? "nulls-first" : "nulls-last",
    };

    private static SnapshotDto ToDto(Snapshot s) => new()
    {
        SnapshotId = s.SnapshotId,
        ParentSnapshotId = s.ParentSnapshotId,
        SequenceNumber = s.SequenceNumber,
        TimestampMs = s.TimestampMs,
        ManifestList = s.ManifestList,
        Summary = s.Summary.Count == 0 ? null : new Dictionary<string, string>(s.Summary, StringComparer.Ordinal),
        SchemaId = s.SchemaId,
    };

    private static string Require(string? value, string field)
        => string.IsNullOrEmpty(value)
            ? throw new JsonException($"required field '{field}' is missing")
            : value;
}
