using IcebergSharp.Avro;
using IcebergSharp.Tests.Avro.Helpers;
using Shouldly;
using Xunit;

namespace IcebergSharp.Tests.Avro;

public sealed class ManifestListReaderTests
{
    private static readonly ManifestContent[] _expectedMixedContent =
    [
        ManifestContent.Data, ManifestContent.Data, ManifestContent.Deletes,
    ];

    [Fact]
    public async Task ReadsV1ManifestListNullCodec()
    {
        ManifestListEncoder.V1Entry[] entries =
        [
            new ManifestListEncoder.V1Entry
            {
                ManifestPath = "s3://lake/m1.avro",
                ManifestLength = 1234,
                PartitionSpecId = 0,
                AddedSnapshotId = 100,
                AddedFilesCount = 2,
                ExistingFilesCount = 0,
                DeletedFilesCount = 0,
            },
            new ManifestListEncoder.V1Entry
            {
                ManifestPath = "s3://lake/m2.avro",
                ManifestLength = 4321,
                PartitionSpecId = 0,
                AddedSnapshotId = 101,
                AddedFilesCount = 0,
                ExistingFilesCount = 3,
                DeletedFilesCount = 1,
            },
        ];

        var bytes = ManifestListEncoder.EncodeV1(entries);
        using var stream = new MemoryStream(bytes);
        List<ManifestFile> result = await ToListAsync(ManifestListReader.ReadAsync(stream));

        result.Count.ShouldBe(2);
        result[0].ManifestPath.ShouldBe("s3://lake/m1.avro");
        result[0].ManifestLength.ShouldBe(1234);
        result[0].AddedSnapshotId.ShouldBe(100);
        result[0].AddedFilesCount.ShouldBe(2);
        result[0].FormatVersion.ShouldBe(1);
        result[0].Content.ShouldBe(ManifestContent.Data);

        result[1].ManifestPath.ShouldBe("s3://lake/m2.avro");
        result[1].DeletedFilesCount.ShouldBe(1);
    }

    [Fact]
    public async Task ReadsV1ManifestListWithDeflateCodec()
    {
        ManifestListEncoder.V1Entry[] entries =
        [
            new ManifestListEncoder.V1Entry
            {
                ManifestPath = "s3://lake/compressed.avro",
                ManifestLength = 999,
                PartitionSpecId = 0,
                AddedSnapshotId = 200,
                AddedFilesCount = 5,
                ExistingFilesCount = 5,
                DeletedFilesCount = 0,
            },
        ];

        var bytes = ManifestListEncoder.EncodeV1(entries, codec: "deflate");
        using var stream = new MemoryStream(bytes);
        List<ManifestFile> result = await ToListAsync(ManifestListReader.ReadAsync(stream));

        result.Count.ShouldBe(1);
        result[0].ManifestPath.ShouldBe("s3://lake/compressed.avro");
        result[0].AddedFilesCount.ShouldBe(5);
        result[0].ExistingFilesCount.ShouldBe(5);
    }

    [Fact]
    public async Task ReadsV2ManifestListWithMixedContent()
    {
        ManifestListEncoder.V2Entry[] entries =
        [
            new ManifestListEncoder.V2Entry
            {
                ManifestPath = "s3://lake/data-1.avro",
                ManifestLength = 1000,
                PartitionSpecId = 0,
                Content = 0,
                SequenceNumber = 1,
                MinSequenceNumber = 1,
                AddedSnapshotId = 100,
                AddedFilesCount = 1,
                ExistingFilesCount = 0,
                DeletedFilesCount = 0,
                AddedRowsCount = 100,
                ExistingRowsCount = 0,
                DeletedRowsCount = 0,
            },
            new ManifestListEncoder.V2Entry
            {
                ManifestPath = "s3://lake/data-2.avro",
                ManifestLength = 1200,
                PartitionSpecId = 0,
                Content = 0,
                SequenceNumber = 2,
                MinSequenceNumber = 2,
                AddedSnapshotId = 101,
                AddedFilesCount = 0,
                ExistingFilesCount = 1,
                DeletedFilesCount = 0,
                AddedRowsCount = 0,
                ExistingRowsCount = 50,
                DeletedRowsCount = 0,
            },
            new ManifestListEncoder.V2Entry
            {
                ManifestPath = "s3://lake/deletes-1.avro",
                ManifestLength = 500,
                PartitionSpecId = 0,
                Content = 1, // delete
                SequenceNumber = 2,
                MinSequenceNumber = 2,
                AddedSnapshotId = 101,
                AddedFilesCount = 1,
                ExistingFilesCount = 0,
                DeletedFilesCount = 0,
                AddedRowsCount = 10,
                ExistingRowsCount = 0,
                DeletedRowsCount = 0,
            },
        ];

        var bytes = ManifestListEncoder.EncodeV2(entries, codec: "deflate");
        using var stream = new MemoryStream(bytes);
        List<ManifestFile> result = await ToListAsync(ManifestListReader.ReadAsync(stream));

        result.Count.ShouldBe(3);
        result.Select(r => r.Content).ShouldBe(_expectedMixedContent);
        result.Select(r => r.FormatVersion).ShouldAllBe(v => v == 2);
        result[2].ManifestPath.ShouldBe("s3://lake/deletes-1.avro");
        result[2].AddedRowsCount.ShouldBe(10);
    }

    [Fact]
    public async Task StreamCanBeReplayedAfterPositionReset()
    {
        ManifestListEncoder.V1Entry[] entries =
        [
            new ManifestListEncoder.V1Entry
            {
                ManifestPath = "s3://lake/m.avro",
                ManifestLength = 100,
                PartitionSpecId = 0,
                AddedSnapshotId = 1,
                AddedFilesCount = 1,
                ExistingFilesCount = 0,
                DeletedFilesCount = 0,
            },
        ];

        var bytes = ManifestListEncoder.EncodeV1(entries);
        using var stream = new MemoryStream(bytes);

        List<ManifestFile> first = await ToListAsync(ManifestListReader.ReadAsync(stream, new ManifestListReadOptions { LeaveOpen = true }));
        stream.Position = 0;
        List<ManifestFile> second = await ToListAsync(ManifestListReader.ReadAsync(stream));

        first.Count.ShouldBe(1);
        second.Count.ShouldBe(1);
        first[0].ManifestPath.ShouldBe(second[0].ManifestPath);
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
