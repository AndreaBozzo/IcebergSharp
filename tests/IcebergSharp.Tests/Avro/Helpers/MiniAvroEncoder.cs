using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace IcebergSharp.Tests.Avro.Helpers;

/// <summary>
/// Bare-bones Avro OCF writer used by Phase 2 tests to build fixtures in
/// memory. Derived directly from the Avro 1.11 spec sections "Binary Encoding"
/// and "Object Container Files" — intentionally independent of the
/// IcebergSharp.Avro reader's internal model so a bug in the reader cannot
/// silently masquerade as correctness here.
/// </summary>
/// <remarks>
/// Supports: null + deflate codec, primitive types (boolean, int, long, float,
/// double, bytes, string), fixed, records, arrays, maps (as Iceberg-style
/// array&lt;kv-record&gt;), union[null, T]. Not a general encoder.
/// </remarks>
internal sealed class MiniAvroEncoder : IDisposable
{
    public void Dispose()
    {
        _output.Dispose();
        _blockBody.Dispose();
    }

    private static readonly byte[] _magic = "Obj\x01"u8.ToArray();
    private static readonly byte[] _sync = new byte[]
    {
        0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17,
        0x18, 0x19, 0x1A, 0x1B, 0x1C, 0x1D, 0x1E, 0x1F,
    };

    private readonly MemoryStream _output = new();
    private readonly MemoryStream _blockBody = new();
    private readonly string _codec;
    private int _recordCount;
    private bool _headerWritten;

    public MiniAvroEncoder(string schemaJson, string codec = "null", IDictionary<string, byte[]>? extraMetadata = null)
    {
        if (codec is not ("null" or "deflate"))
        {
            throw new ArgumentException($"unsupported codec '{codec}'");
        }

        _codec = codec;
        WriteHeader(schemaJson, codec, extraMetadata);
    }

    public byte[] ToArray()
    {
        if (_recordCount > 0)
        {
            FlushBlock();
        }

        return _output.ToArray();
    }

    public void StartRecord() => _recordCount++;

    public void WriteBoolean(bool value) => _blockBody.WriteByte((byte)(value ? 1 : 0));

    public void WriteInt(int value) => WriteLong(value);

    public void WriteLong(long value)
    {
        // Zig-zag encode, then varint.
        var zz = (ulong)((value << 1) ^ (value >> 63));
        while ((zz & ~0x7FUL) != 0)
        {
            _blockBody.WriteByte((byte)((zz & 0x7F) | 0x80));
            zz >>= 7;
        }

        _blockBody.WriteByte((byte)zz);
    }

    public void WriteFloat(float value)
    {
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteSingleLittleEndian(b, value);
        _blockBody.Write(b);
    }

    public void WriteDouble(double value)
    {
        Span<byte> b = stackalloc byte[8];
        BinaryPrimitives.WriteDoubleLittleEndian(b, value);
        _blockBody.Write(b);
    }

    public void WriteString(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        WriteLong(bytes.Length);
        _blockBody.Write(bytes);
    }

    public void WriteBytes(ReadOnlySpan<byte> value)
    {
        WriteLong(value.Length);
        _blockBody.Write(value);
    }

    public void WriteFixed(ReadOnlySpan<byte> value) => _blockBody.Write(value);

    /// <summary>Writes the null branch of a [null, T] union.</summary>
    public void WriteUnionNull(int nullBranchIndex) => WriteLong(nullBranchIndex);

    /// <summary>Writes the non-null branch tag of a [null, T] union; the caller writes the value next.</summary>
    public void WriteUnionNonNull(int nullBranchIndex) => WriteLong(nullBranchIndex == 0 ? 1 : 0);

    /// <summary>Writes a single-block array prefix; caller writes <paramref name="count"/> items and then calls <see cref="EndArrayOrMap"/>.</summary>
    public void StartArrayBlock(long count) => WriteLong(count);

    public void EndArrayOrMap() => WriteLong(0);

    public void FlushBlock()
    {
        if (_recordCount == 0)
        {
            return;
        }

        byte[] body = _blockBody.ToArray();
        byte[] payload = _codec == "deflate" ? Deflate(body) : body;

        WriteVarLong(_output, _recordCount);
        WriteVarLong(_output, payload.Length);
        _output.Write(payload);
        _output.Write(_sync);

        _blockBody.SetLength(0);
        _recordCount = 0;
    }

    private void WriteHeader(string schemaJson, string codec, IDictionary<string, byte[]>? extraMetadata)
    {
        if (_headerWritten)
        {
            throw new InvalidOperationException("header already written");
        }

        _output.Write(_magic);

        // Metadata map: encoded as one block with negative-count prefix (entry count + byte size), then 0.
        var keys = new List<KeyValuePair<string, byte[]>>
        {
            new("avro.schema", Encoding.UTF8.GetBytes(schemaJson)),
            new("avro.codec", Encoding.UTF8.GetBytes(codec)),
        };
        if (extraMetadata is not null)
        {
            foreach (KeyValuePair<string, byte[]> kv in extraMetadata)
            {
                keys.Add(kv);
            }
        }

        WriteVarLong(_output, keys.Count);
        foreach (KeyValuePair<string, byte[]> kv in keys)
        {
            var keyBytes = Encoding.UTF8.GetBytes(kv.Key);
            WriteVarLong(_output, keyBytes.Length);
            _output.Write(keyBytes);
            WriteVarLong(_output, kv.Value.Length);
            _output.Write(kv.Value);
        }

        WriteVarLong(_output, 0);

        _output.Write(_sync);
        _headerWritten = true;
    }

    private static void WriteVarLong(Stream s, long value)
    {
        var zz = (ulong)((value << 1) ^ (value >> 63));
        while ((zz & ~0x7FUL) != 0)
        {
            s.WriteByte((byte)((zz & 0x7F) | 0x80));
            zz >>= 7;
        }

        s.WriteByte((byte)zz);
    }

    private static byte[] Deflate(byte[] body)
    {
        using var ms = new MemoryStream();
        using (var ds = new DeflateStream(ms, CompressionLevel.Fastest, leaveOpen: true))
        {
            ds.Write(body);
        }

        return ms.ToArray();
    }
}
