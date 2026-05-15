namespace IcebergSharp.Avro.Internal.Codec;

internal interface IBlockCodec
{
    /// <summary>Codec name as it appears in the OCF header (<c>null</c>, <c>deflate</c>).</summary>
    string Name { get; }

    /// <summary>
    /// Decodes <paramref name="source"/> into <paramref name="destination"/>, resizing
    /// <paramref name="destination"/> via the array pool if it isn't large enough.
    /// Returns the number of valid bytes in <paramref name="destination"/>.
    /// </summary>
    int Decode(ReadOnlySpan<byte> source, ref byte[] destination);
}
