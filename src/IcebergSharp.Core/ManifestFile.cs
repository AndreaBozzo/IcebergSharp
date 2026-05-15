using System.Collections.ObjectModel;

namespace IcebergSharp;

/// <summary>
/// Distinguishes a manifest that lists data files (the default) from one that
/// lists delete files. v1 manifests are always <see cref="Data"/>; v2 manifests
/// carry the flag explicitly per spec field 517.
/// </summary>
public enum ManifestContent
{
    Data = 0,
    Deletes = 1,
}

/// <summary>
/// Per-partition-column summary embedded in a manifest-list entry. The reader
/// passes <see cref="LowerBound"/> / <see cref="UpperBound"/> through as raw
/// bytes — the encoding is the Iceberg single-value byte format keyed by the
/// partition column's type, which Phase 4 decodes against the table schema.
/// </summary>
public sealed class FieldSummary : IEquatable<FieldSummary>
{
    public bool ContainsNull { get; }
    public bool? ContainsNaN { get; }
    public ReadOnlyMemory<byte> LowerBound { get; }
    public ReadOnlyMemory<byte> UpperBound { get; }

    public FieldSummary(bool containsNull, bool? containsNaN, ReadOnlySpan<byte> lowerBound, ReadOnlySpan<byte> upperBound)
    {
        ContainsNull = containsNull;
        ContainsNaN = containsNaN;
        LowerBound = lowerBound.IsEmpty ? ReadOnlyMemory<byte>.Empty : lowerBound.ToArray();
        UpperBound = upperBound.IsEmpty ? ReadOnlyMemory<byte>.Empty : upperBound.ToArray();
    }

    public bool Equals(FieldSummary? other)
        => other is not null
        && ContainsNull == other.ContainsNull
        && ContainsNaN == other.ContainsNaN
        && LowerBound.Span.SequenceEqual(other.LowerBound.Span)
        && UpperBound.Span.SequenceEqual(other.UpperBound.Span);

    public override bool Equals(object? obj) => Equals(obj as FieldSummary);

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(ContainsNull);
        hc.Add(ContainsNaN);
        hc.AddBytes(LowerBound.Span);
        hc.AddBytes(UpperBound.Span);
        return hc.ToHashCode();
    }
}

/// <summary>
/// One entry of a snapshot's manifest-list file. Points at an Iceberg manifest
/// (an Avro file listing data or delete files) and carries the per-partition
/// bounds the planner needs to prune at the manifest level before opening it.
/// </summary>
public sealed class ManifestFile
{
    public string ManifestPath { get; }
    public long ManifestLength { get; }
    public int PartitionSpecId { get; }
    public ManifestContent Content { get; }
    public long SequenceNumber { get; }
    public long MinSequenceNumber { get; }
    public long AddedSnapshotId { get; }
    public int AddedFilesCount { get; }
    public int ExistingFilesCount { get; }
    public int DeletedFilesCount { get; }
    public long AddedRowsCount { get; }
    public long ExistingRowsCount { get; }
    public long DeletedRowsCount { get; }
    public IReadOnlyList<FieldSummary> Partitions { get; }
    public ReadOnlyMemory<byte> KeyMetadata { get; }
    public int FormatVersion { get; }

    public ManifestFile(
        string manifestPath,
        long manifestLength,
        int partitionSpecId,
        ManifestContent content,
        long sequenceNumber,
        long minSequenceNumber,
        long addedSnapshotId,
        int addedFilesCount,
        int existingFilesCount,
        int deletedFilesCount,
        long addedRowsCount,
        long existingRowsCount,
        long deletedRowsCount,
        IReadOnlyList<FieldSummary>? partitions,
        ReadOnlySpan<byte> keyMetadata,
        int formatVersion)
    {
        ArgumentException.ThrowIfNullOrEmpty(manifestPath);
        if (formatVersion is < 1 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(formatVersion), formatVersion, "supported manifest format versions are 1 and 2");
        }

        ManifestPath = manifestPath;
        ManifestLength = manifestLength;
        PartitionSpecId = partitionSpecId;
        Content = content;
        SequenceNumber = sequenceNumber;
        MinSequenceNumber = minSequenceNumber;
        AddedSnapshotId = addedSnapshotId;
        AddedFilesCount = addedFilesCount;
        ExistingFilesCount = existingFilesCount;
        DeletedFilesCount = deletedFilesCount;
        AddedRowsCount = addedRowsCount;
        ExistingRowsCount = existingRowsCount;
        DeletedRowsCount = deletedRowsCount;
        Partitions = partitions is null
            ? []
            : new ReadOnlyCollection<FieldSummary>([.. partitions]);
        KeyMetadata = keyMetadata.IsEmpty ? ReadOnlyMemory<byte>.Empty : keyMetadata.ToArray();
        FormatVersion = formatVersion;
    }
}
