namespace IcebergSharp.Avro.Internal.Ocf;

/// <summary>
/// Parsed Avro Object Container File header — magic, codec name, schema JSON,
/// sync bytes, and any extra metadata keys the writer attached (Iceberg uses
/// these for <c>partition-spec</c>, <c>schema</c>, <c>format-version</c>).
/// </summary>
internal sealed class OcfHeader
{
    /// <summary>Avro OCF magic: <c>Obj\x01</c>.</summary>
    public static ReadOnlySpan<byte> Magic => "Obj\x01"u8;

    public const int SyncMarkerSize = 16;

    public string SchemaJson { get; }
    public string Codec { get; }
    public byte[] Sync { get; }
    public IReadOnlyDictionary<string, byte[]> Metadata { get; }

    public OcfHeader(string schemaJson, string codec, byte[] sync, IReadOnlyDictionary<string, byte[]> metadata)
    {
        SchemaJson = schemaJson;
        Codec = codec;
        Sync = sync;
        Metadata = metadata;
    }
}
