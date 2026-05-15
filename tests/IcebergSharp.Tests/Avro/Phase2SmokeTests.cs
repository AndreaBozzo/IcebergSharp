using IcebergSharp.Avro;
using IcebergSharp.Json;
using IcebergSharp.Tests.Avro.Helpers;
using Shouldly;
using Xunit;

namespace IcebergSharp.Tests.Avro;

/// <summary>
/// End-to-end smoke test that wires Phase 1 (TableMetadata JSON parsing) to
/// Phase 2 (Avro manifest reading). Demonstrates the integration Phase 3 will
/// own via FileIO: given a snapshot, follow manifest_list → manifest →
/// data-file paths and collect every file the snapshot references.
/// </summary>
public sealed class Phase2SmokeTests
{
    private static readonly string[] _expectedDataFilePaths =
    [
        "s3://lake/d/a1.parquet",
        "s3://lake/d/a2.parquet",
        "s3://lake/d/b1.parquet",
        "s3://lake/d/b2.parquet",
    ];

    [Fact]
    public async Task SnapshotToDataFilePathsRoundTrip()
    {
        // Lay out a synthetic table on a temp directory:
        //   table/metadata.json
        //   table/snap-1.avro (manifest list)
        //   table/manifest-a.avro
        //   table/manifest-b.avro
        var dir = Directory.CreateTempSubdirectory("icebergsharp-phase2-smoke-");
        try
        {
            var manifestAPath = Path.Combine(dir.FullName, "manifest-a.avro");
            var manifestBPath = Path.Combine(dir.FullName, "manifest-b.avro");
            var snapPath = Path.Combine(dir.FullName, "snap-1.avro");
            var metaPath = Path.Combine(dir.FullName, "metadata.json");

            // ---- write two manifests (each has two data file entries) ----
            byte[] manifestA = ManifestEncoder.EncodeV2(new[]
            {
                new ManifestEncoder.V2Entry
                {
                    Status = 1, SnapshotId = 1, SequenceNumber = 1, FileSequenceNumber = 1,
                    Content = 0, FilePath = "s3://lake/d/a1.parquet", RecordCount = 100, FileSizeInBytes = 1000,
                },
                new ManifestEncoder.V2Entry
                {
                    Status = 1, SnapshotId = 1, SequenceNumber = 1, FileSequenceNumber = 1,
                    Content = 0, FilePath = "s3://lake/d/a2.parquet", RecordCount = 200, FileSizeInBytes = 2000,
                },
            });
            await File.WriteAllBytesAsync(manifestAPath, manifestA);

            byte[] manifestB = ManifestEncoder.EncodeV2(new[]
            {
                new ManifestEncoder.V2Entry
                {
                    Status = 1, SnapshotId = 1, SequenceNumber = 1, FileSequenceNumber = 1,
                    Content = 0, FilePath = "s3://lake/d/b1.parquet", RecordCount = 50, FileSizeInBytes = 500,
                },
                new ManifestEncoder.V2Entry
                {
                    Status = 1, SnapshotId = 1, SequenceNumber = 1, FileSequenceNumber = 1,
                    Content = 0, FilePath = "s3://lake/d/b2.parquet", RecordCount = 75, FileSizeInBytes = 750,
                },
            });
            await File.WriteAllBytesAsync(manifestBPath, manifestB);

            // ---- write the manifest list pointing at both manifests ----
            byte[] snap = ManifestListEncoder.EncodeV2(new[]
            {
                new ManifestListEncoder.V2Entry
                {
                    ManifestPath = manifestAPath, ManifestLength = manifestA.Length,
                    PartitionSpecId = 0, Content = 0,
                    SequenceNumber = 1, MinSequenceNumber = 1, AddedSnapshotId = 1,
                    AddedFilesCount = 2, ExistingFilesCount = 0, DeletedFilesCount = 0,
                    AddedRowsCount = 300, ExistingRowsCount = 0, DeletedRowsCount = 0,
                },
                new ManifestListEncoder.V2Entry
                {
                    ManifestPath = manifestBPath, ManifestLength = manifestB.Length,
                    PartitionSpecId = 0, Content = 0,
                    SequenceNumber = 1, MinSequenceNumber = 1, AddedSnapshotId = 1,
                    AddedFilesCount = 2, ExistingFilesCount = 0, DeletedFilesCount = 0,
                    AddedRowsCount = 125, ExistingRowsCount = 0, DeletedRowsCount = 0,
                },
            });
            await File.WriteAllBytesAsync(snapPath, snap);

            // ---- write a TableMetadata pointing at the snapshot file ----
            var metaJson = $$"""
            {
              "format-version": 2,
              "table-uuid": "11111111-2222-3333-4444-555555555555",
              "location": "{{dir.FullName.Replace("\\", "/")}}",
              "last-sequence-number": 1,
              "last-updated-ms": 1700000000000,
              "last-column-id": 1,
              "current-schema-id": 0,
              "schemas": [{ "type": "struct", "schema-id": 0, "fields": [{ "id": 1, "name": "x", "required": false, "type": "long" }] }],
              "default-spec-id": 0,
              "partition-specs": [{ "spec-id": 0, "fields": [] }],
              "last-partition-id": 999,
              "default-sort-order-id": 0,
              "sort-orders": [{ "order-id": 0, "fields": [] }],
              "properties": {},
              "current-snapshot-id": 1,
              "snapshots": [{
                "snapshot-id": 1,
                "sequence-number": 1,
                "timestamp-ms": 1700000000000,
                "manifest-list": "{{snapPath.Replace("\\", "/")}}",
                "summary": { "operation": "append" },
                "schema-id": 0
              }]
            }
            """;
            await File.WriteAllTextAsync(metaPath, metaJson);

            // ---- now do what Phase 3 would do: load metadata, walk the tree ----
            TableMetadata md = TableMetadataJson.Parse(await File.ReadAllTextAsync(metaPath));
            Snapshot current = md.CurrentSnapshot.ShouldNotBeNull();

            var dataFilePaths = new List<string>();
            await using (FileStream manifestListStream = File.OpenRead(current.ManifestList))
            {
                await foreach (ManifestFile mf in ManifestListReader.ReadAsync(manifestListStream))
                {
                    await using FileStream manifestStream = File.OpenRead(mf.ManifestPath);
                    await foreach (ManifestEntry entry in ManifestReader.ReadAsync(manifestStream))
                    {
                        dataFilePaths.Add(entry.DataFile.FilePath);
                    }
                }
            }

            dataFilePaths.Count.ShouldBe(4);
            dataFilePaths.ShouldBe(_expectedDataFilePaths, ignoreOrder: false);
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}
