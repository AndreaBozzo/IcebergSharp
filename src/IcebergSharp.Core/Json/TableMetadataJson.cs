using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using IcebergSharp.Types;

namespace IcebergSharp.Json;

/// <summary>
/// Reads and writes Iceberg <c>metadata.json</c> documents. Public entry-point
/// for the metadata parser. AOT-safe: all (de)serialization flows through the
/// source-generated <see cref="IcebergJsonContext"/>.
/// </summary>
public static class TableMetadataJson
{
    private static readonly IcebergTypeJsonConverter _typeConverter = new();

    public static TableMetadata Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return Parse(Encoding.UTF8.GetBytes(json));
    }

    public static TableMetadata Parse(ReadOnlySpan<byte> utf8Json)
    {
        TableMetadataDto dto = JsonSerializer.Deserialize(utf8Json, IcebergJsonContext.Default.TableMetadataDto)
            ?? throw new JsonException("empty or null metadata document");
        return MetadataMapper.ToDomain(dto);
    }

    public static TableMetadata Parse(Stream utf8Json)
    {
        ArgumentNullException.ThrowIfNull(utf8Json);
        TableMetadataDto dto = JsonSerializer.Deserialize(utf8Json, IcebergJsonContext.Default.TableMetadataDto)
            ?? throw new JsonException("empty or null metadata document");
        return MetadataMapper.ToDomain(dto);
    }

    public static string Serialize(TableMetadata metadata, bool writeIndented = false)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        TableMetadataDto dto = MetadataMapper.ToDto(metadata);
        JsonTypeInfo<TableMetadataDto> typeInfo = writeIndented ? IndentedTypeInfo.Value : IcebergJsonContext.Default.TableMetadataDto;
        return JsonSerializer.Serialize(dto, typeInfo);
    }

    public static IcebergType ParseType(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var bytes = Encoding.UTF8.GetBytes(json);
        var reader = new Utf8JsonReader(bytes);
        if (!reader.Read())
        {
            throw new JsonException("empty type document");
        }

        IcebergType result = _typeConverter.Read(ref reader, typeof(IcebergType), IcebergJsonContext.Default.Options);

        // A well-formed type document has exactly one top-level value; reject
        // trailing tokens so callers can't smuggle a second JSON value past us.
        if (reader.Read())
        {
            throw new JsonException($"unexpected trailing token {reader.TokenType} after Iceberg type");
        }

        return result;
    }

    public static string SerializeType(IcebergType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            _typeConverter.Write(writer, type, IcebergJsonContext.Default.Options);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static class IndentedTypeInfo
    {
        public static readonly JsonTypeInfo<TableMetadataDto> Value = BuildIndented();

        private static JsonTypeInfo<TableMetadataDto> BuildIndented()
        {
            var options = new JsonSerializerOptions(IcebergJsonContext.Default.Options) { WriteIndented = true };
            var ctx = new IcebergJsonContext(options);
            return ctx.TableMetadataDto;
        }
    }
}
