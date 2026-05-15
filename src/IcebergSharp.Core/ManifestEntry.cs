using System.Collections.ObjectModel;

namespace IcebergSharp;

/// <summary>
/// Status of a <see cref="ManifestEntry"/> relative to the snapshot that wrote
/// the manifest. Matches Iceberg spec field 0.
/// </summary>
public enum ManifestEntryStatus
{
    Existing = 0,
    Added = 1,
    Deleted = 2,
}

/// <summary>
/// Distinguishes regular data files from delete files. v1 data files are
/// always <see cref="Data"/>; v2 entries carry the flag explicitly per spec
/// field 134. Phase 1 (read-only, COW-only) treats delete content as a signal
/// to skip — see README.
/// </summary>
public enum DataFileContent
{
    Data = 0,
    PositionDeletes = 1,
    EqualityDeletes = 2,
}

/// <summary>
/// Data file storage format. The raw spec string is kept on
/// <see cref="DataFile.FileFormatRaw"/> so unknown formats (e.g. future
/// additions to the Iceberg spec) survive a round-trip without forcing this
/// enum to grow.
/// </summary>
public enum DataFileFormat
{
    Unknown = 0,
    Parquet,
    Orc,
    Avro,
}

/// <summary>
/// One data file recorded in a manifest. Carries the file's location, format,
/// partition tuple, row count, byte size, and per-column statistics that the
/// planner uses for stats pruning.
/// </summary>
public sealed class DataFile
{
    public DataFileContent Content { get; }
    public string FilePath { get; }
    public DataFileFormat FileFormat { get; }
    public string FileFormatRaw { get; }
    public PartitionValues Partition { get; }
    public long RecordCount { get; }
    public long FileSizeInBytes { get; }
    public IReadOnlyDictionary<int, long> ColumnSizes { get; }
    public IReadOnlyDictionary<int, long> ValueCounts { get; }
    public IReadOnlyDictionary<int, long> NullValueCounts { get; }
    public IReadOnlyDictionary<int, long> NanValueCounts { get; }
    public IReadOnlyDictionary<int, ReadOnlyMemory<byte>> LowerBounds { get; }
    public IReadOnlyDictionary<int, ReadOnlyMemory<byte>> UpperBounds { get; }
    public ReadOnlyMemory<byte> KeyMetadata { get; }
    public IReadOnlyList<long> SplitOffsets { get; }
    public IReadOnlyList<int> EqualityIds { get; }
    public int? SortOrderId { get; }

    public DataFile(
        DataFileContent content,
        string filePath,
        string fileFormatRaw,
        PartitionValues partition,
        long recordCount,
        long fileSizeInBytes,
        IReadOnlyDictionary<int, long>? columnSizes,
        IReadOnlyDictionary<int, long>? valueCounts,
        IReadOnlyDictionary<int, long>? nullValueCounts,
        IReadOnlyDictionary<int, long>? nanValueCounts,
        IReadOnlyDictionary<int, ReadOnlyMemory<byte>>? lowerBounds,
        IReadOnlyDictionary<int, ReadOnlyMemory<byte>>? upperBounds,
        ReadOnlySpan<byte> keyMetadata,
        IReadOnlyList<long>? splitOffsets,
        IReadOnlyList<int>? equalityIds,
        int? sortOrderId)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        ArgumentException.ThrowIfNullOrEmpty(fileFormatRaw);
        ArgumentNullException.ThrowIfNull(partition);

        Content = content;
        FilePath = filePath;
        FileFormatRaw = fileFormatRaw;
        FileFormat = ParseFormat(fileFormatRaw);
        Partition = partition;
        RecordCount = recordCount;
        FileSizeInBytes = fileSizeInBytes;
        ColumnSizes = CopyDict(columnSizes);
        ValueCounts = CopyDict(valueCounts);
        NullValueCounts = CopyDict(nullValueCounts);
        NanValueCounts = CopyDict(nanValueCounts);
        LowerBounds = CopyDict(lowerBounds);
        UpperBounds = CopyDict(upperBounds);
        KeyMetadata = keyMetadata.IsEmpty ? ReadOnlyMemory<byte>.Empty : keyMetadata.ToArray();
        SplitOffsets = splitOffsets is null ? [] : new ReadOnlyCollection<long>([.. splitOffsets]);
        EqualityIds = equalityIds is null ? [] : new ReadOnlyCollection<int>([.. equalityIds]);
        SortOrderId = sortOrderId;
    }

    private static DataFileFormat ParseFormat(string raw)
    {
        // Iceberg writes the format as an upper-case enum symbol ("PARQUET"),
        // but we accept any casing to be forgiving of catalog-side rewrites.
        if (raw.Equals("PARQUET", StringComparison.OrdinalIgnoreCase))
        {
            return DataFileFormat.Parquet;
        }

        if (raw.Equals("ORC", StringComparison.OrdinalIgnoreCase))
        {
            return DataFileFormat.Orc;
        }

        if (raw.Equals("AVRO", StringComparison.OrdinalIgnoreCase))
        {
            return DataFileFormat.Avro;
        }

        return DataFileFormat.Unknown;
    }

    private static IReadOnlyDictionary<int, TValue> CopyDict<TValue>(IReadOnlyDictionary<int, TValue>? source)
    {
        if (source is null || source.Count == 0)
        {
            return EmptyReadOnlyDict<TValue>.Instance;
        }

        var copy = new Dictionary<int, TValue>(source.Count);
        foreach (KeyValuePair<int, TValue> kv in source)
        {
            copy[kv.Key] = kv.Value;
        }

        return new ReadOnlyDictionary<int, TValue>(copy);
    }

    private static class EmptyReadOnlyDict<TValue>
    {
        public static readonly IReadOnlyDictionary<int, TValue> Instance = new ReadOnlyDictionary<int, TValue>(new Dictionary<int, TValue>(0));
    }
}

/// <summary>
/// One row of an Iceberg manifest: a <see cref="DataFile"/> plus the
/// status/sequence/snapshot tagging that lets the planner decide whether the
/// file is part of the snapshot being scanned.
/// </summary>
public sealed class ManifestEntry
{
    public ManifestEntryStatus Status { get; }
    public long? SnapshotId { get; }
    public long? SequenceNumber { get; }
    public long? FileSequenceNumber { get; }
    public DataFile DataFile { get; }

    public ManifestEntry(
        ManifestEntryStatus status,
        long? snapshotId,
        long? sequenceNumber,
        long? fileSequenceNumber,
        DataFile dataFile)
    {
        ArgumentNullException.ThrowIfNull(dataFile);
        Status = status;
        SnapshotId = snapshotId;
        SequenceNumber = sequenceNumber;
        FileSequenceNumber = fileSequenceNumber;
        DataFile = dataFile;
    }
}
