using System.Buffers;
using System.IO.Compression;

namespace IcebergSharp.Avro.Internal.Codec;

/// <summary>
/// Avro's <c>deflate</c> codec is raw DEFLATE (no zlib header). Wraps
/// <see cref="DeflateStream"/> in decompress mode over the source bytes.
/// </summary>
internal sealed class DeflateCodec : IBlockCodec
{
    public static DeflateCodec Instance { get; } = new();
    private DeflateCodec() { }

    public string Name => "deflate";

    public int Decode(ReadOnlySpan<byte> source, ref byte[] destination)
    {
        // System.IO.Compression doesn't accept ReadOnlySpan; copy the source
        // into a rented buffer-backed MemoryStream. Renting is cheap relative
        // to the decompression itself.
        var sourceArr = ArrayPool<byte>.Shared.Rent(source.Length);
        try
        {
            source.CopyTo(sourceArr);
            using var src = new MemoryStream(sourceArr, 0, source.Length, writable: false);
            using var deflate = new DeflateStream(src, CompressionMode.Decompress, leaveOpen: false);

            var totalWritten = 0;
            while (true)
            {
                if (totalWritten >= destination.Length)
                {
                    var grown = ArrayPool<byte>.Shared.Rent(destination.Length * 2);
                    Buffer.BlockCopy(destination, 0, grown, 0, totalWritten);
                    ArrayPool<byte>.Shared.Return(destination);
                    destination = grown;
                }

                var n = deflate.Read(destination, totalWritten, destination.Length - totalWritten);
                if (n == 0)
                {
                    break;
                }

                totalWritten += n;
            }

            return totalWritten;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(sourceArr);
        }
    }
}
