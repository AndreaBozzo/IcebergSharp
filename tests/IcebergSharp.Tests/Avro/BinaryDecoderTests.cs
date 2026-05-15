using IcebergSharp.Avro.Internal.Decode;
using IcebergSharp.Avro.Internal.Errors;
using IcebergSharp.Avro.Internal.Schema;
using Shouldly;
using Xunit;

namespace IcebergSharp.Tests.Avro;

public sealed class BinaryDecoderTests
{
    [Theory]
    [InlineData(0L, new byte[] { 0x00 })]
    [InlineData(-1L, new byte[] { 0x01 })]
    [InlineData(1L, new byte[] { 0x02 })]
    [InlineData(-2L, new byte[] { 0x03 })]
    [InlineData(2L, new byte[] { 0x04 })]
    [InlineData(63L, new byte[] { 0x7E })]
    [InlineData(-64L, new byte[] { 0x7F })]
    [InlineData(64L, new byte[] { 0x80, 0x01 })]
    [InlineData(8192L, new byte[] { 0x80, 0x80, 0x01 })]
    public void ReadLongZigzagVarint(long expected, byte[] bytes)
    {
        var decoder = new BinaryDecoder(bytes);
        decoder.ReadLong().ShouldBe(expected);
    }

    [Fact]
    public void ReadLongMinValueRoundtrips()
    {
        byte[] encoded = [0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x01];
        var decoder = new BinaryDecoder(encoded);
        decoder.ReadLong().ShouldBe(long.MinValue);
    }

    [Fact]
    public void ReadLongMaxValueRoundtrips()
    {
        byte[] encoded = [0xFE, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x01];
        var decoder = new BinaryDecoder(encoded);
        decoder.ReadLong().ShouldBe(long.MaxValue);
    }

    [Fact]
    public void ReadIntRejectsOutOfRangeValue()
    {
        var bytes = EncodeLong((long)int.MaxValue + 1);
        ShouldThrowFromDecoder(bytes, static (ref d) => d.ReadInt());
    }

    [Fact]
    public void NullableReaderReadIntOrNullWrapsLongOverflowAsAvroFormatException()
    {
        var bytes = EncodeLong((long)int.MaxValue + 1);
        ShouldThrowFromDecoder(bytes, static (ref d) =>
            NullableReader.ReadIntOrNull(ref d, new AvroPrimitive(AvroPrimitiveKind.Long)));
    }

    [Fact]
    public void ReadBooleanAcceptsZeroAndOne()
    {
        byte[] bytes = [0x00, 0x01];
        var decoder = new BinaryDecoder(bytes);
        decoder.ReadBoolean().ShouldBeFalse();
        decoder.ReadBoolean().ShouldBeTrue();
    }

    [Fact]
    public void ReadBooleanRejectsOtherValues()
    {
        byte[] bytes = [0x02];
        ShouldThrowFromDecoder(bytes, static (ref d) => d.ReadBoolean());
    }

    [Fact]
    public void ReadFloatLittleEndian()
    {
        byte[] bytes = [0x00, 0x00, 0xC0, 0x3F];
        var decoder = new BinaryDecoder(bytes);
        decoder.ReadFloat().ShouldBe(1.5f);
    }

    [Fact]
    public void ReadDoubleLittleEndian()
    {
        byte[] bytes = [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xF8, 0x3F];
        var decoder = new BinaryDecoder(bytes);
        decoder.ReadDouble().ShouldBe(1.5);
    }

    [Fact]
    public void ReadStringUtf8MultiByte()
    {
        var payload = System.Text.Encoding.UTF8.GetBytes("café 🦀");
        var bytes = new byte[1 + payload.Length];
        bytes[0] = (byte)(payload.Length << 1);
        Buffer.BlockCopy(payload, 0, bytes, 1, payload.Length);

        var decoder = new BinaryDecoder(bytes);
        decoder.ReadString().ShouldBe("café 🦀");
    }

    [Fact]
    public void ReadStringEmpty()
    {
        byte[] bytes = [0x00];
        var decoder = new BinaryDecoder(bytes);
        decoder.ReadString().ShouldBe(string.Empty);
    }

    [Fact]
    public void ReadBytesRoundTrip()
    {
        byte[] payload = [0xDE, 0xAD, 0xBE, 0xEF];
        byte[] bytes = [(byte)(payload.Length << 1), .. payload];

        var decoder = new BinaryDecoder(bytes);
        var result = decoder.ReadBytesSpan().ToArray();
        result.ShouldBe(payload);
    }

    [Fact]
    public void ReadBytesRejectsLengthBeyondInt32()
    {
        var bytes = EncodeLong((long)int.MaxValue + 1);
        ShouldThrowFromDecoder(bytes, static (ref d) => d.ReadBytesSpan().ToArray());
    }

    [Fact]
    public void ReadBlockCountPositiveCount()
    {
        byte[] bytes = [0x06];
        var decoder = new BinaryDecoder(bytes);
        decoder.ReadBlockCount().ShouldBe(3);
    }

    [Fact]
    public void ReadBlockCountNegativeConsumesByteSizeHeader()
    {
        byte[] bytes = [0x05, 0x54];
        var decoder = new BinaryDecoder(bytes);
        decoder.ReadBlockCount().ShouldBe(3);
        decoder.EndOfBuffer.ShouldBeTrue();
    }

    [Fact]
    public void ReadBlockCountRejectsNegativeByteSizeHeader()
    {
        byte[] bytes = [0x01, 0x01];
        ShouldThrowFromDecoder(bytes, static (ref d) => d.ReadBlockCount());
    }

    [Fact]
    public void ReadBlockCountZeroTerminates()
    {
        byte[] bytes = [0x00];
        var decoder = new BinaryDecoder(bytes);
        decoder.ReadBlockCount().ShouldBe(0);
    }

    [Fact]
    public void ReadFixedReturnsExactSize()
    {
        byte[] bytes = [0x01, 0x02, 0x03, 0x04, 0x05];
        var decoder = new BinaryDecoder(bytes);
        ReadOnlySpan<byte> span = decoder.ReadFixed(3);
        span.ToArray().ShouldBe([0x01, 0x02, 0x03]);
        decoder.Position.ShouldBe(3);
    }

    [Fact]
    public void ReadLongTruncatedVarintThrows()
    {
        byte[] bytes = [0x80];
        ShouldThrowFromDecoder(bytes, static (ref d) => d.ReadLong());
    }

    [Fact]
    public void ReadFixedTruncatedThrows()
    {
        byte[] bytes = [0x01, 0x02];
        ShouldThrowFromDecoder(bytes, static (ref d) => d.ReadFixed(5).ToArray());
    }

    [Fact]
    public void ReadFixedRejectsNegativeSize()
    {
        byte[] bytes = [0x01, 0x02];
        ShouldThrowFromDecoder(bytes, static (ref d) => d.ReadFixed(-1).ToArray());
    }

    private delegate void DecoderAction(ref BinaryDecoder d);

    private static void ShouldThrowFromDecoder(byte[] bytes, DecoderAction action)
    {
        Should.Throw<AvroFormatException>(() =>
        {
            var decoder = new BinaryDecoder(bytes);
            action(ref decoder);
        });
    }

    private static byte[] EncodeLong(long value)
    {
        var bytes = new List<byte>();
        var zz = (ulong)((value << 1) ^ (value >> 63));
        while ((zz & ~0x7FUL) != 0)
        {
            bytes.Add((byte)((zz & 0x7F) | 0x80));
            zz >>= 7;
        }

        bytes.Add((byte)zz);
        return [.. bytes];
    }
}
