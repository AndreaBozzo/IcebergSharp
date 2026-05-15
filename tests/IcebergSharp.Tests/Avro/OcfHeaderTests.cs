using IcebergSharp.Avro.Internal.Ocf;
using IcebergSharp.Tests.Avro.Helpers;
using Shouldly;
using Xunit;

namespace IcebergSharp.Tests.Avro;

public sealed class OcfHeaderTests
{
    [Fact]
    public async Task InitializeReadsSchemaAndCodecFromMetadata()
    {
        const string Schema = """{"type":"record","name":"r","fields":[{"name":"x","type":"long","field-id":1}]}""";
        var enc = new MiniAvroEncoder(Schema, "null");
        enc.StartRecord();
        enc.WriteLong(42);

        using var stream = new MemoryStream(enc.ToArray());
        await using var reader = new OcfReader(stream, leaveOpen: true, maxBlockSize: 1024);
        await reader.InitializeAsync(default);

        reader.Header.SchemaJson.ShouldBe(Schema);
        reader.Header.Codec.ShouldBe("null");
        reader.Header.Sync.Length.ShouldBe(16);
    }

    [Fact]
    public async Task InitializeSupportsDeflateCodec()
    {
        const string Schema = """{"type":"record","name":"r","fields":[{"name":"x","type":"long","field-id":1}]}""";
        var enc = new MiniAvroEncoder(Schema, "deflate");
        enc.StartRecord();
        enc.WriteLong(7);

        using var stream = new MemoryStream(enc.ToArray());
        await using var reader = new OcfReader(stream, leaveOpen: true, maxBlockSize: 1024);
        await reader.InitializeAsync(default);
        reader.Header.Codec.ShouldBe("deflate");
    }

    [Fact]
    public async Task InitializeRejectsBadMagic()
    {
        byte[] bytes = [(byte)'O', (byte)'b', (byte)'j', 0x02 /* wrong */];
        using var stream = new MemoryStream(bytes);
        await using var reader = new OcfReader(stream, leaveOpen: true, maxBlockSize: 1024);
        await Should.ThrowAsync<Exception>(async () => await reader.InitializeAsync(default));
    }

    [Fact]
    public async Task InitializeRejectsUnknownCodec()
    {
        const string Schema = """{"type":"record","name":"r","fields":[{"name":"x","type":"long","field-id":1}]}""";
        // Build a valid header by hand with avro.codec = "snappy" — easier to use the encoder and patch.
        // Instead, just build minimally via encoder set to "null" then mutate the codec key in metadata.
        var enc = new MiniAvroEncoder(Schema, "null", new Dictionary<string, byte[]>
        {
            // The encoder writes avro.codec first; we add another avro.codec entry which overrides it.
            ["avro.codec"] = System.Text.Encoding.UTF8.GetBytes("snappy"),
        });

        // No records — header-only file.
        using var stream = new MemoryStream(enc.ToArray());
        await using var reader = new OcfReader(stream, leaveOpen: true, maxBlockSize: 1024);
        await Should.ThrowAsync<Exception>(async () => await reader.InitializeAsync(default));
    }
}
