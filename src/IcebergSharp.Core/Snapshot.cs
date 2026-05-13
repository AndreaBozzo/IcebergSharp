namespace IcebergSharp;

public sealed class Snapshot
{
    public long SnapshotId { get; }
    public long? ParentSnapshotId { get; }
    public long SequenceNumber { get; }
    public long TimestampMs { get; }
    public string ManifestList { get; }
    public IReadOnlyDictionary<string, string> Summary { get; }
    public int? SchemaId { get; }

    public Snapshot(
        long snapshotId,
        long? parentSnapshotId,
        long sequenceNumber,
        long timestampMs,
        string manifestList,
        IReadOnlyDictionary<string, string>? summary,
        int? schemaId)
    {
        ArgumentException.ThrowIfNullOrEmpty(manifestList);
        SnapshotId = snapshotId;
        ParentSnapshotId = parentSnapshotId;
        SequenceNumber = sequenceNumber;
        TimestampMs = timestampMs;
        ManifestList = manifestList;
        Summary = summary ?? new Dictionary<string, string>(0);
        SchemaId = schemaId;
    }

    /// <summary>The <c>operation</c> tag from the snapshot summary, if present.</summary>
    public string? Operation => Summary.TryGetValue("operation", out var v) ? v : null;
}

public sealed class SnapshotLogEntry(long timestampMs, long snapshotId)
{
    public long TimestampMs { get; } = timestampMs;
    public long SnapshotId { get; } = snapshotId;
}

public sealed class MetadataLogEntry
{
    public long TimestampMs { get; }
    public string MetadataFile { get; }

    public MetadataLogEntry(long timestampMs, string metadataFile)
    {
        ArgumentException.ThrowIfNullOrEmpty(metadataFile);
        TimestampMs = timestampMs;
        MetadataFile = metadataFile;
    }
}

public sealed class SnapshotRef
{
    public long SnapshotId { get; }
    public string Type { get; }
    public int? MinSnapshotsToKeep { get; }
    public long? MaxSnapshotAgeMs { get; }
    public long? MaxRefAgeMs { get; }

    public SnapshotRef(long snapshotId, string type, int? minSnapshotsToKeep, long? maxSnapshotAgeMs, long? maxRefAgeMs)
    {
        ArgumentException.ThrowIfNullOrEmpty(type);
        SnapshotId = snapshotId;
        Type = type;
        MinSnapshotsToKeep = minSnapshotsToKeep;
        MaxSnapshotAgeMs = maxSnapshotAgeMs;
        MaxRefAgeMs = maxRefAgeMs;
    }

    public bool IsBranch => string.Equals(Type, "branch", StringComparison.Ordinal);
    public bool IsTag => string.Equals(Type, "tag", StringComparison.Ordinal);
}
