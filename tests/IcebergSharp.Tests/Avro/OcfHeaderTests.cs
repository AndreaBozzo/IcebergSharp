using System.Text;
using IcebergSharp.Avro.Internal.Errors;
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
        using var enc = new MiniAvroEncoder(Schema, "null");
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
        using var enc = new MiniAvroEncoder(Schema, "deflate");
        enc.StartRecord();
        enc.WriteLong(7);

        using var stream = new MemoryStream(enc.ToArray());
        await using var reader = new OcfReader(stream, leaveOpen: true, maxBlockSize: 1024);
        await reader.InitializeAsync(default);
        reader.Header.Codec.ShouldBe("deflate");
    }

    [Fact]
    public async Task InitializeRejectsNegativeMetadataBlockByteSize()
    {
        var bytes = new List<byte>();
        bytes.AddRange("Obj\x01"u8);
        WriteLong(bytes, -1); // one metadata entry, followed by byte-size header
        WriteLong(bytes, -1); // invalid negative block byte size

        using var stream = new MemoryStream([.. bytes]);
        await using var reader = new OcfReader(stream, leaveOpen: true, maxBlockSize: 1024);
        await Should.ThrowAsync<AvroFormatException>(async () => await reader.InitializeAsync(default));
    }

    [Fact]
    public async Task InitializeRejectsOversizedMetadataValueBeforeAllocating()
    {
        var bytes = new List<byte>();
        bytes.AddRange("Obj\x01"u8);
        WriteLong(bytes, 1);
        WriteString(bytes, "avro.schema");
        WriteLong(bytes, 16 * 1024 * 1024 + 1L);

        using var stream = new MemoryStream([.. bytes]);
        await using var reader = new OcfReader(stream, leaveOpen: true, maxBlockSize: 1024);
        await Should.ThrowAsync<AvroFormatException>(async () => await reader.InitializeAsync(default));
    }

    [Fact]
    public async Task ReadNextBlockRejectsRecordCountAboveConfiguredLimit()
    {
        const string Schema = """{"type":"record","name":"r","fields":[{"name":"x","type":"long","field-id":1}]}""";
        using var enc = new MiniAvroEncoder(Schema, "null");
        enc.StartRecord();
        enc.WriteLong(1);
        enc.StartRecord();
        enc.WriteLong(2);

        using var stream = new MemoryStream(enc.ToArray());
        await using var reader = new OcfReader(stream, leaveOpen: true, maxBlockSize: 1024, maxBlockRecordCount: 1);
        await reader.InitializeAsync(default);

        await Should.ThrowAsync<AvroFormatException>(async () => await reader.ReadNextBlockAsync(default));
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
        using var enc = new MiniAvroEncoder(Schema, "null", new Dictionary<string, byte[]>
        {
            // The encoder writes avro.codec first; we add another avro.codec entry which overrides it.
            ["avro.codec"] = System.Text.Encoding.UTF8.GetBytes("snappy"),
        });

        // No records — header-only file.
        using var stream = new MemoryStream(enc.ToArray());
        await using var reader = new OcfReader(stream, leaveOpen: true, maxBlockSize: 1024);
        await Should.ThrowAsync<Exception>(async () => await reader.InitializeAsync(default));
    }

    private static void WriteString(List<byte> output, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        WriteLong(output, bytes.Length);
        output.AddRange(bytes);
    }

    private static void WriteLong(List<byte> output, long value)
    {
        var zz = (ulong)((value << 1) ^ (value >> 63));
        while ((zz & ~0x7FUL) != 0)
        {
            output.Add((byte)((zz & 0x7F) | 0x80));
            zz >>= 7;
        }

        output.Add((byte)zz);
    }
}
