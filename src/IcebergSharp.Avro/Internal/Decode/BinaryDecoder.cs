using System.Buffers.Binary;
using System.Text;
using IcebergSharp.Avro.Internal.Errors;

namespace IcebergSharp.Avro.Internal.Decode;

/// <summary>
/// Cursor over an in-memory Avro binary block. Read methods advance
/// <see cref="Position"/>; all primitives are decoded directly out of the
/// underlying span — no allocation per read except where the caller asks for a
/// materialised string/byte[].
/// </summary>
internal ref struct BinaryDecoder
{
    private readonly ReadOnlySpan<byte> _buffer;
    private int _position;

    public BinaryDecoder(ReadOnlySpan<byte> buffer)
    {
        _buffer = buffer;
        _position = 0;
    }

    public readonly int Position => _position;
    public readonly int Length => _buffer.Length;
    public readonly bool EndOfBuffer => _position >= _buffer.Length;

    public bool ReadBoolean()
    {
        EnsureBytes(1);
        var b = _buffer[_position++];
        if (b > 1)
        {
            throw new AvroFormatException($"boolean must be 0 or 1, got 0x{b:X2}");
        }

        return b == 1;
    }

    public int ReadInt()
    {
        var value = ReadLong();
        if (value is < int.MinValue or > int.MaxValue)
        {
            throw new AvroFormatException($"int value {value} is outside Int32 range");
        }

        return (int)value;
    }

    public long ReadLong()
    {
        // Zig-zag varint, little-endian, 7 bits per byte. At most 10 bytes for a long.
        long value = 0;
        var shift = 0;
        while (true)
        {
            if (_position >= _buffer.Length)
            {
                throw new AvroFormatException("truncated varint");
            }

            var b = _buffer[_position++];
            value |= (long)(b & 0x7F) << shift;
            if ((b & 0x80) == 0)
            {
                break;
            }

            shift += 7;
            if (shift > 63)
            {
                throw new AvroFormatException("varint too long for long");
            }
        }

        // Zig-zag decode.
        return (long)((ulong)value >> 1) ^ -(value & 1L);
    }

    public float ReadFloat()
    {
        EnsureBytes(4);
        var v = BinaryPrimitives.ReadSingleLittleEndian(_buffer.Slice(_position, 4));
        _position += 4;
        return v;
    }

    public double ReadDouble()
    {
        EnsureBytes(8);
        var v = BinaryPrimitives.ReadDoubleLittleEndian(_buffer.Slice(_position, 8));
        _position += 8;
        return v;
    }

    /// <summary>Reads the next length-prefixed byte sequence and returns a span into the underlying buffer (no copy).</summary>
    public ReadOnlySpan<byte> ReadBytesSpan()
    {
        var len = ReadLong();
        if (len < 0)
        {
            throw new AvroFormatException($"negative bytes length {len}");
        }

        if (len > int.MaxValue)
        {
            throw new AvroFormatException($"bytes length {len} exceeds supported maximum {int.MaxValue}");
        }

        if (len == 0)
        {
            return [];
        }

        EnsureBytes((int)len);
        ReadOnlySpan<byte> span = _buffer.Slice(_position, (int)len);
        _position += (int)len;
        return span;
    }

    public string ReadString()
    {
        ReadOnlySpan<byte> bytes = ReadBytesSpan();
        return bytes.IsEmpty ? string.Empty : Encoding.UTF8.GetString(bytes);
    }

    public ReadOnlySpan<byte> ReadFixed(int size)
    {
        if (size < 0)
        {
            throw new AvroFormatException($"fixed size must be non-negative, got {size}");
        }

        EnsureBytes(size);
        ReadOnlySpan<byte> span = _buffer.Slice(_position, size);
        _position += size;
        return span;
    }

    /// <summary>
    /// Reads the next block header of an array or map: returns the count of
    /// items in this block (positive) and skips the byte-size header if the
    /// block was prefixed with a negative count. A return of 0 terminates the
    /// container.
    /// </summary>
    public long ReadBlockCount()
    {
        var count = ReadLong();
        if (count < 0)
        {
            if (count == long.MinValue)
            {
                throw new AvroFormatException("array/map block count is too small to negate");
            }

            // Negative count means: -count items follow, prefixed with their byte size.
            var byteSize = ReadLong(); // byte size, ignored — we read records by element count.
            if (byteSize < 0)
            {
                throw new AvroFormatException($"negative array/map block byte size {byteSize}");
            }

            return -count;
        }

        return count;
    }

    /// <summary>Reads a union branch index (zigzag long).</summary>
    public int ReadUnionBranch() => ReadInt();

    private readonly void EnsureBytes(int count)
    {
        if (count < 0)
        {
            throw new AvroFormatException($"byte count must be non-negative, got {count}");
        }

        if (count > _buffer.Length - _position)
        {
            throw new AvroFormatException($"truncated buffer (need {count} bytes, have {_buffer.Length - _position})");
        }
    }
}
