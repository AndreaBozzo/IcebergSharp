using System.Runtime.CompilerServices;
using System.Text;
using IcebergSharp.Avro.Internal.Decode;
using IcebergSharp.Avro.Internal.Errors;
using IcebergSharp.Avro.Internal.Ocf;
using IcebergSharp.Avro.Internal.Schema;

namespace IcebergSharp.Avro;

/// <summary>
/// Reads an Iceberg manifest-list file (an Avro OCF whose records describe
/// <see cref="ManifestFile"/>s) into a streaming sequence.
/// </summary>
/// <remarks>
/// The reader is async at the I/O layer but decodes each block synchronously;
/// every yielded <see cref="ManifestFile"/> comes from an already-buffered
/// decompressed block, so the inner loop has no suspension points.
/// </remarks>
public static class ManifestListReader
{
    public static IAsyncEnumerable<ManifestFile> ReadAsync(Stream stream, CancellationToken cancellationToken = default)
        => ReadAsync(stream, options: null, cancellationToken);

    public static async IAsyncEnumerable<ManifestFile> ReadAsync(
        Stream stream,
        ManifestListReadOptions? options,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        options ??= new ManifestListReadOptions();

        await using var reader = new OcfReader(stream, options.LeaveOpen, options.MaxBlockSize, options.MaxBlockRecordCount);
        await reader.InitializeAsync(cancellationToken).ConfigureAwait(false);

        AvroSchema parsedSchema = AvroSchemaParser.Parse(reader.Header.SchemaJson);
        if (parsedSchema is not AvroRecord record)
        {
            throw new AvroFormatException($"manifest list root schema must be a record, got {parsedSchema.GetType().Name}");
        }

        var formatVersion = DetectFormatVersion(reader.Header.Metadata, record);

        while (await reader.ReadNextBlockAsync(cancellationToken).ConfigureAwait(false))
        {
            // Materialise the block sync; BinaryDecoder is a ref struct and can't
            // cross a yield boundary.
            List<ManifestFile> entries = DecodeBlock(reader, record, formatVersion);
            foreach (ManifestFile m in entries)
            {
                yield return m;
            }
        }
    }

    private static List<ManifestFile> DecodeBlock(OcfReader reader, AvroRecord record, int formatVersion)
    {
        var result = new List<ManifestFile>(reader.CurrentRecordCount);
        BinaryDecoder decoder = reader.OpenBlockDecoder();
        for (var i = 0; i < reader.CurrentRecordCount; i++)
        {
            result.Add(ManifestFileSink.Decode(ref decoder, record, formatVersion));
        }

        if (!decoder.EndOfBuffer)
        {
            throw new AvroFormatException($"block has {decoder.Length - decoder.Position} unread bytes after {reader.CurrentRecordCount} records");
        }

        return result;
    }

    private static int DetectFormatVersion(IReadOnlyDictionary<string, byte[]> metadata, AvroRecord record)
    {
        if (metadata.TryGetValue("format-version", out var bytes))
        {
            var s = Encoding.UTF8.GetString(bytes);
            if (int.TryParse(s, out var v) && v is >= 1 and <= 2)
            {
                return v;
            }
        }

        // v2 manifest-list records carry sequence_number (515) and content (517);
        // v1 records do not. Use that as the structural signal when metadata is silent.
        foreach (AvroRecordField f in record.Fields)
        {
            if (f.FieldId == Internal.Decode.IcebergFieldIds.SequenceNumber)
            {
                return 2;
            }
        }

        return 1;
    }
}
