using System.Buffers;
using System.Text;
using IcebergSharp.Avro.Internal.Codec;
using IcebergSharp.Avro.Internal.Decode;
using IcebergSharp.Avro.Internal.Errors;

namespace IcebergSharp.Avro.Internal.Ocf;

/// <summary>
/// Async block iterator over an Avro Object Container File. Reads the header on
/// <see cref="InitializeAsync"/>, then yields one decompressed block at a time
/// via <see cref="ReadNextBlockAsync"/>. Buffers are pooled and returned on
/// dispose; callers must consume <see cref="CurrentBlock"/> before requesting
/// the next block.
/// </summary>
internal sealed class OcfReader : IAsyncDisposable
{
    private readonly Stream _stream;
    private readonly bool _leaveOpen;
    private readonly int _maxBlockSize;

    private byte[] _compressedBuffer = [];
    private byte[] _decompressedBuffer = [];
    private int _currentBlockLength;
    private int _currentRecordCount;
    private long _streamOffset;
    private OcfHeader? _header;
    private IBlockCodec? _codec;
    private bool _initialized;

    public OcfReader(Stream stream, bool leaveOpen, int maxBlockSize)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBlockSize);

        _stream = stream;
        _leaveOpen = leaveOpen;
        _maxBlockSize = maxBlockSize;
    }

    public OcfHeader Header => _header
        ?? throw new InvalidOperationException("call InitializeAsync first");

    public ReadOnlySpan<byte> CurrentBlock => _decompressedBuffer.AsSpan(0, _currentBlockLength);

    public int CurrentRecordCount => _currentRecordCount;

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        if (_initialized)
        {
            return;
        }

        await ReadMagicAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<string, byte[]> metadata = await ReadHeaderMetadataAsync(cancellationToken).ConfigureAwait(false);
        var sync = await ReadExactAsync(OcfHeader.SyncMarkerSize, cancellationToken).ConfigureAwait(false);

        if (!metadata.TryGetValue("avro.schema", out var schemaBytes))
        {
            throw new AvroFormatException("OCF header is missing 'avro.schema'", _streamOffset);
        }

        var codecName = "null";
        if (metadata.TryGetValue("avro.codec", out var codecBytes))
        {
            codecName = Encoding.UTF8.GetString(codecBytes);
        }

        _codec = codecName switch
        {
            "null" => NullCodec.Instance,
            "deflate" => DeflateCodec.Instance,
            _ => throw new AvroFormatException($"unsupported codec '{codecName}'", _streamOffset),
        };

        var schemaJson = Encoding.UTF8.GetString(schemaBytes);
        _header = new OcfHeader(schemaJson, codecName, sync, metadata);
        _initialized = true;
    }

    public async ValueTask<bool> ReadNextBlockAsync(CancellationToken cancellationToken)
    {
        if (!_initialized)
        {
            throw new InvalidOperationException("call InitializeAsync first");
        }

        // Block header: long(record-count) long(byte-size). Read varints byte-by-byte
        // since we don't know the encoded length up front.
        var blockStartOffset = _streamOffset;
        var recordCountResult = await TryReadVarLongAsync(cancellationToken).ConfigureAwait(false);
        if (recordCountResult is null)
        {
            return false; // clean EOF before block header
        }

        var recordCount = recordCountResult.Value;
        var byteSize = await ReadVarLongAsync(cancellationToken).ConfigureAwait(false);

        if (recordCount <= 0)
        {
            throw new AvroFormatException($"invalid block record count {recordCount}", blockStartOffset);
        }

        if (recordCount > int.MaxValue)
        {
            throw new AvroFormatException($"block record count {recordCount} exceeds supported maximum {int.MaxValue}", blockStartOffset);
        }

        if (byteSize <= 0 || byteSize > _maxBlockSize)
        {
            throw new AvroFormatException($"invalid block byte size {byteSize} (max {_maxBlockSize})", blockStartOffset);
        }

        await EnsureCompressedCapacityAsync((int)byteSize, cancellationToken).ConfigureAwait(false);
        await ReadExactIntoAsync(_compressedBuffer.AsMemory(0, (int)byteSize), cancellationToken).ConfigureAwait(false);

        // Decompress into the decompressed buffer (resized inside the codec if necessary).
        if (_decompressedBuffer.Length == 0)
        {
            _decompressedBuffer = ArrayPool<byte>.Shared.Rent(Math.Max(4096, (int)byteSize));
        }

        _currentBlockLength = _codec!.Decode(_compressedBuffer.AsSpan(0, (int)byteSize), ref _decompressedBuffer);
        if (_currentBlockLength > _maxBlockSize)
        {
            throw new AvroFormatException($"decompressed block size {_currentBlockLength} exceeds limit {_maxBlockSize}", blockStartOffset);
        }

        _currentRecordCount = (int)recordCount;

        // Verify the trailing sync marker.
        var sync = await ReadExactAsync(OcfHeader.SyncMarkerSize, cancellationToken).ConfigureAwait(false);
        if (!sync.AsSpan().SequenceEqual(_header!.Sync))
        {
            throw new AvroFormatException("sync marker mismatch", _streamOffset);
        }

        return true;
    }

    public async ValueTask DisposeAsync()
    {
        if (_compressedBuffer.Length > 0)
        {
            ArrayPool<byte>.Shared.Return(_compressedBuffer);
            _compressedBuffer = [];
        }

        if (_decompressedBuffer.Length > 0)
        {
            ArrayPool<byte>.Shared.Return(_decompressedBuffer);
            _decompressedBuffer = [];
        }

        if (!_leaveOpen)
        {
            await _stream.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async ValueTask ReadMagicAsync(CancellationToken cancellationToken)
    {
        var magic = await ReadExactAsync(OcfHeader.Magic.Length, cancellationToken).ConfigureAwait(false);
        if (!magic.AsSpan().SequenceEqual(OcfHeader.Magic))
        {
            throw new AvroFormatException(
                $"invalid Avro OCF magic: 0x{Convert.ToHexString(magic)}; expected Obj 01", 0);
        }
    }

    private async ValueTask<IReadOnlyDictionary<string, byte[]>> ReadHeaderMetadataAsync(CancellationToken cancellationToken)
    {
        // Read the entire metadata map into memory; it's tiny in practice.
        // We need to buffer enough to drive a sync BinaryDecoder over it.
        var dict = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        while (true)
        {
            var count = await ReadVarLongAsync(cancellationToken).ConfigureAwait(false);
            if (count == 0)
            {
                return dict;
            }

            long entries;
            if (count < 0)
            {
                // Negative count: -count entries, followed by a byte-size header. We ignore the size.
                entries = -count;
                _ = await ReadVarLongAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                entries = count;
            }

            for (long i = 0; i < entries; i++)
            {
                var key = await ReadVarStringAsync(cancellationToken).ConfigureAwait(false);
                var value = await ReadVarBytesAsync(cancellationToken).ConfigureAwait(false);
                dict[key] = value;
            }
        }
    }

    private async ValueTask EnsureCompressedCapacityAsync(int size, CancellationToken cancellationToken)
    {
        if (_compressedBuffer.Length < size)
        {
            if (_compressedBuffer.Length > 0)
            {
                ArrayPool<byte>.Shared.Return(_compressedBuffer);
            }

            _compressedBuffer = ArrayPool<byte>.Shared.Rent(size);
        }

        await ValueTask.CompletedTask.ConfigureAwait(false);
        _ = cancellationToken; // cancellation is checked on the actual stream reads
    }

    private async ValueTask<byte[]> ReadExactAsync(int count, CancellationToken cancellationToken)
    {
        var buffer = new byte[count];
        await ReadExactIntoAsync(buffer, cancellationToken).ConfigureAwait(false);
        return buffer;
    }

    private async ValueTask ReadExactIntoAsync(Memory<byte> destination, CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < destination.Length)
        {
            var n = await _stream.ReadAsync(destination[total..], cancellationToken).ConfigureAwait(false);
            if (n == 0)
            {
                throw new AvroFormatException($"unexpected end of stream after {_streamOffset} bytes (need {destination.Length - total} more)", _streamOffset);
            }

            total += n;
            _streamOffset += n;
        }
    }

    private async ValueTask<long?> TryReadVarLongAsync(CancellationToken cancellationToken)
    {
        // Returns null on clean EOF before any byte is read; otherwise reads a full varint.
        var firstByte = new byte[1];
        var n = await _stream.ReadAsync(firstByte.AsMemory(0, 1), cancellationToken).ConfigureAwait(false);
        if (n == 0)
        {
            return null;
        }

        _streamOffset += 1;

        long value = firstByte[0] & 0x7F;
        var shift = 7;
        if ((firstByte[0] & 0x80) != 0)
        {
            value |= await ReadRemainingVarLongAsync(shift, cancellationToken).ConfigureAwait(false);
        }

        return (long)((ulong)value >> 1) ^ -(value & 1L);
    }

    private async ValueTask<long> ReadVarLongAsync(CancellationToken cancellationToken)
    {
        var v = await TryReadVarLongAsync(cancellationToken).ConfigureAwait(false) ?? throw new AvroFormatException("unexpected EOF while reading varint", _streamOffset);
        return v;
    }

    private async ValueTask<long> ReadRemainingVarLongAsync(int initialShift, CancellationToken cancellationToken)
    {
        var b = new byte[1];
        long acc = 0;
        var shift = initialShift;
        while (true)
        {
            var n = await _stream.ReadAsync(b.AsMemory(0, 1), cancellationToken).ConfigureAwait(false);
            if (n == 0)
            {
                throw new AvroFormatException("truncated varint", _streamOffset);
            }

            _streamOffset += 1;
            acc |= (long)(b[0] & 0x7F) << shift;
            if ((b[0] & 0x80) == 0)
            {
                return acc;
            }

            shift += 7;
            if (shift > 63)
            {
                throw new AvroFormatException("varint too long", _streamOffset);
            }
        }
    }

    private async ValueTask<string> ReadVarStringAsync(CancellationToken cancellationToken)
    {
        var len = await ReadVarLongAsync(cancellationToken).ConfigureAwait(false);
        if (len < 0)
        {
            throw new AvroFormatException($"negative string length {len}", _streamOffset);
        }

        if (len > int.MaxValue)
        {
            throw new AvroFormatException($"string length {len} exceeds supported maximum {int.MaxValue}", _streamOffset);
        }

        if (len == 0)
        {
            return string.Empty;
        }

        var buf = await ReadExactAsync((int)len, cancellationToken).ConfigureAwait(false);
        return Encoding.UTF8.GetString(buf);
    }

    private async ValueTask<byte[]> ReadVarBytesAsync(CancellationToken cancellationToken)
    {
        var len = await ReadVarLongAsync(cancellationToken).ConfigureAwait(false);
        if (len < 0)
        {
            throw new AvroFormatException($"negative bytes length {len}", _streamOffset);
        }

        if (len > int.MaxValue)
        {
            throw new AvroFormatException($"bytes length {len} exceeds supported maximum {int.MaxValue}", _streamOffset);
        }

        return len == 0 ? [] : await ReadExactAsync((int)len, cancellationToken).ConfigureAwait(false);
    }

    // BinaryDecoder over the current decompressed block for sinks to use.
    public BinaryDecoder OpenBlockDecoder() => new(CurrentBlock);
}
