using System.Buffers;

namespace IcebergSharp.Avro.Internal.Codec;

internal sealed class NullCodec : IBlockCodec
{
    public static NullCodec Instance { get; } = new();
    private NullCodec() { }

    public string Name => "null";

    public int Decode(ReadOnlySpan<byte> source, ref byte[] destination)
    {
        if (destination.Length < source.Length)
        {
            ArrayPool<byte>.Shared.Return(destination);
            destination = ArrayPool<byte>.Shared.Rent(source.Length);
        }

        source.CopyTo(destination);
        return source.Length;
    }
}
