using IcebergSharp.Avro;
using IcebergSharp.Tests.Avro.Helpers;
using Shouldly;
using Xunit;

namespace IcebergSharp.Tests.Avro;

public sealed class ManifestReaderTests
{
    [Fact]
    public async Task ReadsV1ManifestWithMixedStatus()
    {
        ManifestEncoder.V1Entry[] entries =
        [
            new ManifestEncoder.V1Entry
            {
                Status = 1, // Added
                SnapshotId = 100,
                FilePath = "s3://lake/data/file-a.parquet",
                RecordCount = 1000,
                FileSizeInBytes = 5_000_000,
            },
            new ManifestEncoder.V1Entry
            {
                Status = 0, // Existing
                SnapshotId = 99,
                FilePath = "s3://lake/data/file-b.parquet",
                RecordCount = 500,
                FileSizeInBytes = 2_500_000,
            },
            new ManifestEncoder.V1Entry
            {
                Status = 0,
                SnapshotId = 99,
                FilePath = "s3://lake/data/file-c.parquet",
                RecordCount = 200,
                FileSizeInBytes = 1_000_000,
            },
            new ManifestEncoder.V1Entry
            {
                Status = 2, // Deleted
                SnapshotId = 100,
                FilePath = "s3://lake/data/file-d.parquet",
                RecordCount = 50,
                FileSizeInBytes = 250_000,
            },
        ];

        var bytes = ManifestEncoder.EncodeV1(entries);
        using var stream = new MemoryStream(bytes);
        List<ManifestEntry> result = await ToListAsync(ManifestReader.ReadAsync(stream));

        result.Count.ShouldBe(4);
        result[0].Status.ShouldBe(ManifestEntryStatus.Added);
        result[1].Status.ShouldBe(ManifestEntryStatus.Existing);
        result[2].Status.ShouldBe(ManifestEntryStatus.Existing);
        result[3].Status.ShouldBe(ManifestEntryStatus.Deleted);

        result[0].DataFile.FilePath.ShouldBe("s3://lake/data/file-a.parquet");
        result[0].DataFile.FileFormat.ShouldBe(DataFileFormat.Parquet);
        result[0].DataFile.RecordCount.ShouldBe(1000);
        result[0].DataFile.Partition.Count.ShouldBe(0);
        result[0].DataFile.Content.ShouldBe(DataFileContent.Data); // v1 default
    }

    [Fact]
    public async Task ReadsV2ManifestWithStatsAndBounds()
    {
        var entry = new ManifestEncoder.V2Entry
        {
            Status = 1,
            SnapshotId = 100,
            SequenceNumber = 1,
            FileSequenceNumber = 1,
            Content = 0,
            FilePath = "s3://lake/data/file.parquet",
            RecordCount = 1000,
            FileSizeInBytes = 5_000_000,
            ColumnSizes = new() { { 1, 100 }, { 2, 200 } },
            LowerBounds = new() { { 1, [0x00, 0x00, 0x00, 0x01] } },
            UpperBounds = new() { { 1, [0x00, 0x00, 0x03, 0xE8] } },
        };

        var bytes = ManifestEncoder.EncodeV2([entry]);
        using var stream = new MemoryStream(bytes);
        List<ManifestEntry> result = await ToListAsync(ManifestReader.ReadAsync(stream));

        result.Count.ShouldBe(1);
        ManifestEntry e = result[0];
        e.Status.ShouldBe(ManifestEntryStatus.Added);
        e.SnapshotId.ShouldBe(100);
        e.SequenceNumber.ShouldBe(1);
        e.FileSequenceNumber.ShouldBe(1);
        e.DataFile.RecordCount.ShouldBe(1000);
        e.DataFile.ColumnSizes.Count.ShouldBe(2);
        e.DataFile.ColumnSizes[1].ShouldBe(100);
        e.DataFile.ColumnSizes[2].ShouldBe(200);
        e.DataFile.LowerBounds[1].Span.ToArray().ShouldBe([0x00, 0x00, 0x00, 0x01]);
        e.DataFile.UpperBounds[1].Span.ToArray().ShouldBe([0x00, 0x00, 0x03, 0xE8]);
    }

    [Fact]
    public async Task ReadsV2DeleteContentEntriesUnfiltered()
    {
        ManifestEncoder.V2Entry[] entries =
        [
            new ManifestEncoder.V2Entry
            {
                Status = 1, SnapshotId = 100, SequenceNumber = 1, FileSequenceNumber = 1,
                Content = 1, // PositionDeletes
                FilePath = "s3://lake/deletes/d.parquet",
                RecordCount = 10, FileSizeInBytes = 5000,
            },
            new ManifestEncoder.V2Entry
            {
                Status = 1, SnapshotId = 100, SequenceNumber = 1, FileSequenceNumber = 1,
                Content = 2, // EqualityDeletes
                FilePath = "s3://lake/deletes/e.parquet",
                RecordCount = 5, FileSizeInBytes = 2000,
            },
        ];

        var bytes = ManifestEncoder.EncodeV2(entries, codec: "deflate");
        using var stream = new MemoryStream(bytes);
        List<ManifestEntry> result = await ToListAsync(ManifestReader.ReadAsync(stream));

        result.Count.ShouldBe(2);
        result[0].DataFile.Content.ShouldBe(DataFileContent.PositionDeletes);
        result[1].DataFile.Content.ShouldBe(DataFileContent.EqualityDeletes);
    }

    [Fact]
    public async Task StreamReplayAfterPositionReset()
    {
        var entry = new ManifestEncoder.V1Entry
        {
            Status = 1,
            SnapshotId = 1,
            FilePath = "s3://lake/x.parquet",
            RecordCount = 1,
            FileSizeInBytes = 1,
        };
        var bytes = ManifestEncoder.EncodeV1([entry]);
        using var stream = new MemoryStream(bytes);
        List<ManifestEntry> first = await ToListAsync(ManifestReader.ReadAsync(stream, new ManifestReadOptions { LeaveOpen = true }));
        stream.Position = 0;
        List<ManifestEntry> second = await ToListAsync(ManifestReader.ReadAsync(stream));

        first.Count.ShouldBe(1);
        second.Count.ShouldBe(1);
        first[0].DataFile.FilePath.ShouldBe(second[0].DataFile.FilePath);
    }

    private static async Task<List<T>> ToListAsync<T>(IAsyncEnumerable<T> source)
    {
        var list = new List<T>();
        await foreach (T item in source)
        {
            list.Add(item);
        }

        return list;
    }
}
