namespace IcebergSharp.Avro.Internal.Decode;

/// <summary>
/// Iceberg spec field-ids for manifest-list and manifest schemas. Keeping them
/// as named constants makes the sink code read close to the spec text.
/// </summary>
/// <remarks>
/// Source: Apache Iceberg specification, sections "Manifest Lists" and
/// "Manifests". Field-ids are stable across spec versions, even where v1 and
/// v2 use different field names — the id is the contract.
/// </remarks>
internal static class IcebergFieldIds
{
    // manifest_file (manifest list record)
    public const int ManifestPath = 500;
    public const int ManifestLength = 501;
    public const int PartitionSpecId = 502;
    public const int AddedSnapshotId = 503;
    public const int AddedFilesCount = 504; // v1 int; v2 calls this added_data_files_count
    public const int ExistingFilesCount = 505;
    public const int DeletedFilesCount = 506;
    public const int Partitions = 507;
    public const int AddedRowsCount = 512;
    public const int ExistingRowsCount = 513;
    public const int DeletedRowsCount = 514;
    public const int SequenceNumber = 515;
    public const int MinSequenceNumber = 516;
    public const int Content = 517; // manifest_file content (v2)
    public const int KeyMetadataManifest = 519;

    // field_summary (member of manifest_file.partitions array)
    public const int FsContainsNull = 509;
    public const int FsContainsNaN = 518;
    public const int FsLowerBound = 510;
    public const int FsUpperBound = 511;

    // manifest_entry
    public const int Status = 0;
    public const int EntrySnapshotId = 1;
    public const int DataFile = 2;
    public const int EntrySequenceNumber = 3; // v2
    public const int EntryFileSequenceNumber = 4; // v2

    // data_file (member of manifest_entry)
    public const int DfContent = 134; // v2
    public const int DfFilePath = 100;
    public const int DfFileFormat = 101;
    public const int DfPartition = 102;
    public const int DfRecordCount = 103;
    public const int DfFileSizeInBytes = 104;
    public const int DfBlockSizeInBytes = 105; // v1 only
    public const int DfColumnSizes = 108;
    public const int DfValueCounts = 109;
    public const int DfNullValueCounts = 110;
    public const int DfNanValueCounts = 137;
    public const int DfLowerBounds = 125;
    public const int DfUpperBounds = 128;
    public const int DfKeyMetadata = 131;
    public const int DfSplitOffsets = 132;
    public const int DfEqualityIds = 135;
    public const int DfSortOrderId = 140;
}
