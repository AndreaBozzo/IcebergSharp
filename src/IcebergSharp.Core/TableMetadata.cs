using System.Collections.ObjectModel;

namespace IcebergSharp;

/// <summary>
/// In-memory representation of an Iceberg <c>vN/metadata.json</c> file. Holds
/// every schema version, partition spec, sort order, and snapshot the table has
/// ever known about — readers select the active one via <see cref="CurrentSchemaId"/>,
/// <see cref="DefaultSpecId"/>, etc.
/// </summary>
public sealed class TableMetadata
{
    private readonly Schema _currentSchema;
    private readonly PartitionSpec _defaultSpec;
    private readonly SortOrder _defaultSortOrder;
    private readonly Snapshot? _currentSnapshot;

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
        // Defensive copies: prevent callers from mutating the underlying
        // collections after construction.
        Schemas = new ReadOnlyCollection<Schema>([.. schemas]);
        DefaultSpecId = defaultSpecId;
        PartitionSpecs = new ReadOnlyCollection<PartitionSpec>([.. partitionSpecs]);
        LastPartitionId = lastPartitionId;
        DefaultSortOrderId = defaultSortOrderId;
        SortOrders = new ReadOnlyCollection<SortOrder>([.. sortOrders]);
        Properties = new ReadOnlyDictionary<string, string>(properties is null
            ? new Dictionary<string, string>(0, StringComparer.Ordinal)
            : new Dictionary<string, string>(properties, StringComparer.Ordinal));
        CurrentSnapshotId = currentSnapshotId;
        Snapshots = snapshots is null ? [] : new ReadOnlyCollection<Snapshot>([.. snapshots]);
        SnapshotLog = snapshotLog is null ? [] : new ReadOnlyCollection<SnapshotLogEntry>([.. snapshotLog]);
        MetadataLog = metadataLog is null ? [] : new ReadOnlyCollection<MetadataLogEntry>([.. metadataLog]);
        Refs = new ReadOnlyDictionary<string, SnapshotRef>(refs is null
            ? new Dictionary<string, SnapshotRef>(0, StringComparer.Ordinal)
            : new Dictionary<string, SnapshotRef>(refs, StringComparer.Ordinal));

        // Resolve the active variants once. Throwing here moves construction-time
        // errors out of property accessors and gives ToDomain-style parsers a
        // clean failure mode.
        _currentSchema = Schemas.FirstOrDefault(s => s.SchemaId == currentSchemaId)
            ?? throw new ArgumentException($"current-schema-id {currentSchemaId} not present in schemas[]", nameof(currentSchemaId));
        _defaultSpec = PartitionSpecs.FirstOrDefault(s => s.SpecId == defaultSpecId)
            ?? throw new ArgumentException($"default-spec-id {defaultSpecId} not present in partition-specs[]", nameof(defaultSpecId));
        _defaultSortOrder = SortOrders.FirstOrDefault(s => s.OrderId == defaultSortOrderId)
            ?? throw new ArgumentException($"default-sort-order-id {defaultSortOrderId} not present in sort-orders[]", nameof(defaultSortOrderId));
        _currentSnapshot = currentSnapshotId is { } id ? Snapshots.FirstOrDefault(s => s.SnapshotId == id) : null;
    }

    public Schema CurrentSchema => _currentSchema;
    public PartitionSpec DefaultSpec => _defaultSpec;
    public SortOrder DefaultSortOrder => _defaultSortOrder;
    public Snapshot? CurrentSnapshot => _currentSnapshot;
}
