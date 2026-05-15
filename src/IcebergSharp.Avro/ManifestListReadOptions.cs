namespace IcebergSharp.Avro;

public sealed class ManifestListReadOptions
{
    /// <summary>If true, the caller's stream is not disposed when the iterator completes.</summary>
    public bool LeaveOpen { get; init; }

    /// <summary>Hard cap on the size of a single Avro data block, in bytes. Guards against malformed files.</summary>
    public int MaxBlockSize { get; init; } = 64 * 1024 * 1024;

    /// <summary>Hard cap on records declared by a single Avro data block. Guards against hostile block headers.</summary>
    public int MaxBlockRecordCount { get; init; } = 1_000_000;
}
