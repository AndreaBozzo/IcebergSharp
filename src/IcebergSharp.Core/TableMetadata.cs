namespace IcebergSharp;

/// <summary>
/// In-memory representation of an Iceberg <c>vN/metadata.json</c> file. Holds
/// every schema version, partition spec, sort order, and snapshot the table has
/// ever known about — readers select the active one via <see cref="CurrentSchemaId"/>,
/// <see cref="DefaultSpecId"/>, etc.
/// </summary>
public sealed class TableMetadata
{
    public int FormatVersion { get; }
    public string TableUuid { get; }
    public string Location { get; }
    public long LastSequenceNumber { get; }
    public long LastUpdatedMs { get; }
    public int LastColumnId { get; }
    public int CurrentSchemaId { get; }
    public IReadOnlyList<Schema> Schemas { get; }
    public int DefaultSpecId { get; }
    public IReadOnlyList<PartitionSpec> PartitionSpecs { get; }
    public int LastPartitionId { get; }
    public int DefaultSortOrderId { get; }
    public IReadOnlyList<SortOrder> SortOrders { get; }
    public IReadOnlyDictionary<string, string> Properties { get; }
    public long? CurrentSnapshotId { get; }
    public IReadOnlyList<Snapshot> Snapshots { get; }
    public IReadOnlyList<SnapshotLogEntry> SnapshotLog { get; }
    public IReadOnlyList<MetadataLogEntry> MetadataLog { get; }
    public IReadOnlyDictionary<string, SnapshotRef> Refs { get; }

    public TableMetadata(
        int formatVersion,
        string tableUuid,
        string location,
        long lastSequenceNumber,
        long lastUpdatedMs,
        int lastColumnId,
        int currentSchemaId,
        IReadOnlyList<Schema> schemas,
        int defaultSpecId,
        IReadOnlyList<PartitionSpec> partitionSpecs,
        int lastPartitionId,
        int defaultSortOrderId,
        IReadOnlyList<SortOrder> sortOrders,
        IReadOnlyDictionary<string, string>? properties,
        long? currentSnapshotId,
        IReadOnlyList<Snapshot>? snapshots,
        IReadOnlyList<SnapshotLogEntry>? snapshotLog,
        IReadOnlyList<MetadataLogEntry>? metadataLog,
        IReadOnlyDictionary<string, SnapshotRef>? refs)
    {
        if (formatVersion is < 1 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(formatVersion), formatVersion, "supported Iceberg format versions are 1 and 2");
        }

        ArgumentException.ThrowIfNullOrEmpty(tableUuid);
        ArgumentException.ThrowIfNullOrEmpty(location);
        ArgumentNullException.ThrowIfNull(schemas);
        ArgumentNullException.ThrowIfNull(partitionSpecs);
        ArgumentNullException.ThrowIfNull(sortOrders);

        FormatVersion = formatVersion;
        TableUuid = tableUuid;
        Location = location;
        LastSequenceNumber = lastSequenceNumber;
        LastUpdatedMs = lastUpdatedMs;
        LastColumnId = lastColumnId;
        CurrentSchemaId = currentSchemaId;
        Schemas = schemas;
        DefaultSpecId = defaultSpecId;
        PartitionSpecs = partitionSpecs;
        LastPartitionId = lastPartitionId;
        DefaultSortOrderId = defaultSortOrderId;
        SortOrders = sortOrders;
        Properties = properties ?? new Dictionary<string, string>(0);
        CurrentSnapshotId = currentSnapshotId;
        Snapshots = snapshots ?? [];
        SnapshotLog = snapshotLog ?? [];
        MetadataLog = metadataLog ?? [];
        Refs = refs ?? new Dictionary<string, SnapshotRef>(0);
    }

    public Schema CurrentSchema
        => Schemas.FirstOrDefault(s => s.SchemaId == CurrentSchemaId)
           ?? throw new InvalidOperationException($"current-schema-id {CurrentSchemaId} not present in schemas[]");

    public PartitionSpec DefaultSpec
        => PartitionSpecs.FirstOrDefault(s => s.SpecId == DefaultSpecId)
           ?? throw new InvalidOperationException($"default-spec-id {DefaultSpecId} not present in partition-specs[]");

    public SortOrder DefaultSortOrder
        => SortOrders.FirstOrDefault(s => s.OrderId == DefaultSortOrderId)
           ?? throw new InvalidOperationException($"default-sort-order-id {DefaultSortOrderId} not present in sort-orders[]");

    public Snapshot? CurrentSnapshot
        => CurrentSnapshotId is { } id ? Snapshots.FirstOrDefault(s => s.SnapshotId == id) : null;
}
