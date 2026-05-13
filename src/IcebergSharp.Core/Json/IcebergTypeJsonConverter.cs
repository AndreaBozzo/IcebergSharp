using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using IcebergSharp.Types;

namespace IcebergSharp.Json;

/// <summary>
/// Converts Iceberg type encodings — primitive types are JSON strings (<c>"int"</c>),
/// nested types are JSON objects with a discriminator (<c>{"type":"struct", ...}</c>).
/// Walks the reader manually so the whole tree is parsed in one pass without
/// buffering through <see cref="JsonDocument"/>.
/// </summary>
internal sealed class IcebergTypeJsonConverter : JsonConverter<IcebergType>
{
    public override IcebergType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return ReadType(ref reader);
    }

    public override void Write(Utf8JsonWriter writer, IcebergType value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);

        switch (value)
        {
            case StructType s:
                WriteStruct(writer, s);
                break;
            case ListType l:
                WriteList(writer, l);
                break;
            case MapType m:
                WriteMap(writer, m);
                break;
            default:
                writer.WriteStringValue(value.ToString());
                break;
        }
    }

    private static IcebergType ReadType(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var str = reader.GetString()!;
            return IcebergTypeStrings.ParsePrimitive(str);
        }

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException($"expected string or object for Iceberg type, got {reader.TokenType}");
        }

        // Buffer the discriminator + structural payload as we walk.
        string? typeTag = null;
        List<NestedFieldRaw>? structFields = null;
        NestedFieldRaw? elementField = null;
        NestedFieldRaw? keyField = null;
        NestedFieldRaw? valueField = null;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                break;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException($"unexpected token {reader.TokenType} while reading type object");
            }

            var prop = reader.GetString();
            reader.Read();

            switch (prop)
            {
                case "type":
                    typeTag = reader.GetString();
                    break;

                case "fields":
                    structFields = ReadFieldArray(ref reader);
                    break;

                case "element-id":
                    elementField ??= new NestedFieldRaw();
                    elementField.Id = reader.GetInt32();
                    break;
                case "element":
                    elementField ??= new NestedFieldRaw();
                    elementField.Type = ReadType(ref reader);
                    elementField.Name = "element";
                    break;
                case "element-required":
                    elementField ??= new NestedFieldRaw();
                    elementField.Required = reader.GetBoolean();
                    break;

                case "key-id":
                    keyField ??= new NestedFieldRaw();
                    keyField.Id = reader.GetInt32();
                    break;
                case "key":
                    keyField ??= new NestedFieldRaw();
                    keyField.Type = ReadType(ref reader);
                    keyField.Name = "key";
                    keyField.Required = true;
                    break;

                case "value-id":
                    valueField ??= new NestedFieldRaw();
                    valueField.Id = reader.GetInt32();
                    break;
                case "value":
                    valueField ??= new NestedFieldRaw();
                    valueField.Type = ReadType(ref reader);
                    valueField.Name = "value";
                    break;
                case "value-required":
                    valueField ??= new NestedFieldRaw();
                    valueField.Required = reader.GetBoolean();
                    break;

                default:
                    reader.Skip();
                    break;
            }
        }

        switch (typeTag)
        {
            case "struct":
                if (structFields is null)
                {
                    throw new JsonException("struct type missing 'fields' array");
                }

                return new StructType(structFields.Select(BuildField));

            case "list":
                if (elementField?.Type is null)
                {
                    throw new JsonException("list type missing element");
                }

                // Some metadata writers omit element-id / element-required even
                // though the spec defines them. We accept that and fall back to
                // NestedField defaults (0 / false) so we can still round-trip the
                // payload in a canonical form.
                return new ListType(new NestedField(
                    elementField.Id,
                    "element",
                    elementField.Required,
                    elementField.Type));

            case "map":
                if (keyField?.Type is null || valueField?.Type is null)
                {
                    throw new JsonException("map type missing key/value");
                }

                return new MapType(
                    new NestedField(keyField.Id, "key", required: true, keyField.Type),
                    new NestedField(valueField.Id, "value", valueField.Required, valueField.Type));

            default:
                throw new JsonException($"unknown nested type tag: '{typeTag}'");
        }
    }

    private static List<NestedFieldRaw> ReadFieldArray(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException($"expected array for 'fields', got {reader.TokenType}");
        }

        var list = new List<NestedFieldRaw>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                break;
            }

            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException($"expected field object, got {reader.TokenType}");
            }

            list.Add(ReadField(ref reader));
        }

        return list;
    }

    private static NestedFieldRaw ReadField(ref Utf8JsonReader reader)
    {
        var raw = new NestedFieldRaw();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return raw;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException($"unexpected token {reader.TokenType} while reading nested field");
            }

            var prop = reader.GetString();
            reader.Read();

            switch (prop)
            {
                case "id": raw.Id = reader.GetInt32(); break;
                case "name": raw.Name = reader.GetString(); break;
                case "required": raw.Required = reader.GetBoolean(); break;
                case "type": raw.Type = ReadType(ref reader); break;
                case "doc": raw.Doc = reader.GetString(); break;
                case "initial-default": raw.InitialDefault = reader.GetString(); break;
                case "write-default": raw.WriteDefault = reader.GetString(); break;
                default: reader.Skip(); break;
            }
        }

        throw new JsonException("unexpected end of stream while reading field");
    }

    private static NestedField BuildField(NestedFieldRaw raw)
    {
        if (raw.Type is null)
        {
            throw new JsonException($"field {raw.Id} ('{raw.Name}') has no type");
        }

        if (string.IsNullOrEmpty(raw.Name))
        {
            throw new JsonException($"field {raw.Id} has no name");
        }

        // Stay permissive for metadata that omits a required/optional marker:
        // the CLR default remains false, which maps to an optional field.
        return new NestedField(raw.Id, raw.Name, raw.Required, raw.Type, raw.Doc, raw.InitialDefault, raw.WriteDefault);
    }

    private static void WriteStruct(Utf8JsonWriter writer, StructType s)
    {
        writer.WriteStartObject();
        writer.WriteString("type", "struct");
        writer.WritePropertyName("fields");
        writer.WriteStartArray();
        foreach (NestedField f in s.Fields)
        {
            WriteField(writer, f);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteField(Utf8JsonWriter writer, NestedField f)
    {
        writer.WriteStartObject();
        writer.WriteNumber("id", f.Id);
        writer.WriteString("name", f.Name);
        writer.WriteBoolean("required", f.Required);
        writer.WritePropertyName("type");
        WriteAny(writer, f.Type);
        if (f.Doc is not null)
        {
            writer.WriteString("doc", f.Doc);
        }

        if (f.InitialDefault is not null)
        {
            writer.WriteString("initial-default", f.InitialDefault);
        }

        if (f.WriteDefault is not null)
        {
            writer.WriteString("write-default", f.WriteDefault);
        }

        writer.WriteEndObject();
    }

    private static void WriteList(Utf8JsonWriter writer, ListType l)
    {
        writer.WriteStartObject();
        writer.WriteString("type", "list");
        writer.WriteNumber("element-id", l.Element.Id);
        writer.WritePropertyName("element");
        WriteAny(writer, l.Element.Type);
        writer.WriteBoolean("element-required", l.Element.Required);
        writer.WriteEndObject();
    }

    private static void WriteMap(Utf8JsonWriter writer, MapType m)
    {
        writer.WriteStartObject();
        writer.WriteString("type", "map");
        writer.WriteNumber("key-id", m.Key.Id);
        writer.WritePropertyName("key");
        WriteAny(writer, m.Key.Type);
        writer.WriteNumber("value-id", m.Value.Id);
        writer.WritePropertyName("value");
        WriteAny(writer, m.Value.Type);
        writer.WriteBoolean("value-required", m.Value.Required);
        writer.WriteEndObject();
    }

    private static void WriteAny(Utf8JsonWriter writer, IcebergType type)
    {
        switch (type)
        {
            case StructType s: WriteStruct(writer, s); break;
            case ListType l: WriteList(writer, l); break;
            case MapType m: WriteMap(writer, m); break;
            default: writer.WriteStringValue(type.ToString()); break;
        }
    }

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Mutated through ref locals during parsing.")]
    private sealed class NestedFieldRaw
    {
        public int Id;
        public string? Name;
        public bool Required;
        public IcebergType? Type;
        public string? Doc;
        public string? InitialDefault;
        public string? WriteDefault;
    }
}
