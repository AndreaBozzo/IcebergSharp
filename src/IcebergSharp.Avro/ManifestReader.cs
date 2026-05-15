using System.Runtime.CompilerServices;
using IcebergSharp.Avro.Internal.Decode;
using IcebergSharp.Avro.Internal.Errors;
using IcebergSharp.Avro.Internal.Ocf;
using IcebergSharp.Avro.Internal.Schema;

namespace IcebergSharp.Avro;

/// <summary>
/// Reads an Iceberg manifest file (an Avro OCF whose records describe
/// <see cref="ManifestEntry"/>s) into a streaming sequence. Delete-content
/// entries are emitted unfiltered — the caller inspects <see cref="DataFile.Content"/>
/// and skips with a warning per the v1 read-only scope.
/// </summary>
public static class ManifestReader
{
    public static IAsyncEnumerable<ManifestEntry> ReadAsync(Stream stream, CancellationToken cancellationToken = default)
        => ReadAsync(stream, options: null, cancellationToken);

    public static async IAsyncEnumerable<ManifestEntry> ReadAsync(
        Stream stream,
        ManifestReadOptions? options,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        options ??= new ManifestReadOptions();

        await using var reader = new OcfReader(stream, options.LeaveOpen, options.MaxBlockSize, options.MaxBlockRecordCount);
        await reader.InitializeAsync(cancellationToken).ConfigureAwait(false);

        AvroSchema parsedSchema = AvroSchemaParser.Parse(reader.Header.SchemaJson);
        if (parsedSchema is not AvroRecord record)
        {
            throw new AvroFormatException($"manifest root schema must be a record, got {parsedSchema.GetType().Name}");
        }

        var sink = new ManifestEntrySink(record);

        while (await reader.ReadNextBlockAsync(cancellationToken).ConfigureAwait(false))
        {
            List<ManifestEntry> entries = DecodeBlock(reader, sink);
            foreach (ManifestEntry m in entries)
            {
                yield return m;
            }
        }
    }

    private static List<ManifestEntry> DecodeBlock(OcfReader reader, ManifestEntrySink sink)
    {
        var result = new List<ManifestEntry>(reader.CurrentRecordCount);
        BinaryDecoder decoder = reader.OpenBlockDecoder();
        for (var i = 0; i < reader.CurrentRecordCount; i++)
        {
            result.Add(sink.Decode(ref decoder));
        }

        if (!decoder.EndOfBuffer)
        {
            throw new AvroFormatException($"block has {decoder.Length - decoder.Position} unread bytes after {reader.CurrentRecordCount} records");
        }

        return result;
    }
}
