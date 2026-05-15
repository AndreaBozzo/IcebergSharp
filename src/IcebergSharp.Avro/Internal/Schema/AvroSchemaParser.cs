using System.Text;
using System.Text.Json;
using IcebergSharp.Avro.Internal.Errors;

namespace IcebergSharp.Avro.Internal.Schema;

/// <summary>
/// Parses the JSON Avro schema embedded in an OCF header's <c>avro.schema</c>
/// metadata key into the minimal internal model. Hand-rolled
/// <see cref="Utf8JsonReader"/> walk — AOT-safe, no DTOs, no reflection.
/// </summary>
/// <remarks>
/// Only the constructs Iceberg manifests use are supported. Named-type
/// references across records, multi-branch unions other than <c>[null, T]</c>,
/// defaults beyond <c>null</c>, and named-type registries are intentionally
/// rejected. Aliases and unknown metadata are ignored — IcebergSharp.Avro is
/// not a general-purpose Avro library.
/// </remarks>
internal static class AvroSchemaParser
{
    public static AvroSchema Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return Parse(Encoding.UTF8.GetBytes(json));
    }

    public static AvroSchema Parse(ReadOnlySpan<byte> utf8Json)
    {
        var reader = new Utf8JsonReader(utf8Json);
        if (!reader.Read())
        {
            throw new AvroFormatException("empty Avro schema document");
        }

        AvroSchema schema = ReadSchema(ref reader);
        if (reader.Read())
        {
            throw new AvroFormatException($"unexpected trailing token {reader.TokenType} after Avro schema");
        }

        return schema;
    }

    private static AvroSchema ReadSchema(ref Utf8JsonReader reader)
    {
        return reader.TokenType switch
        {
            JsonTokenType.String => ReadStringSchema(ref reader),
            JsonTokenType.StartObject => ReadObjectSchema(ref reader),
            JsonTokenType.StartArray => ReadUnionSchema(ref reader),
            _ => throw new AvroFormatException($"unexpected token {reader.TokenType} for Avro schema"),
        };
    }

    private static AvroPrimitive ReadStringSchema(ref Utf8JsonReader reader)
    {
        var name = reader.GetString() ?? throw new AvroFormatException("null Avro type name");
        return ParsePrimitiveName(name);
    }

    private static AvroPrimitive ParsePrimitiveName(string name)
    {
        return name switch
        {
            "null" => new AvroPrimitive(AvroPrimitiveKind.Null),
            "boolean" => new AvroPrimitive(AvroPrimitiveKind.Boolean),
            "int" => new AvroPrimitive(AvroPrimitiveKind.Int),
            "long" => new AvroPrimitive(AvroPrimitiveKind.Long),
            "float" => new AvroPrimitive(AvroPrimitiveKind.Float),
            "double" => new AvroPrimitive(AvroPrimitiveKind.Double),
            "bytes" => new AvroPrimitive(AvroPrimitiveKind.Bytes),
            "string" => new AvroPrimitive(AvroPrimitiveKind.String),
            _ => throw new AvroFormatException($"unsupported Avro type name '{name}' (named-type references are not supported)"),
        };
    }

    private static AvroUnion ReadUnionSchema(ref Utf8JsonReader reader)
    {
        // Parse the branches in order; we only accept exactly two, exactly one
        // of which is "null".
        var branches = new List<AvroSchema>(2);
        var branchIsNull = new List<bool>(2);
        var sawEndArray = false;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                sawEndArray = true;
                break;
            }

            AvroSchema branch = ReadSchema(ref reader);
            var isNull = branch is AvroPrimitive { Kind: AvroPrimitiveKind.Null };
            branches.Add(branch);
            branchIsNull.Add(isNull);
        }

        if (!sawEndArray)
        {
            throw new AvroFormatException("unexpected end of stream while reading Avro union");
        }

        if (branches.Count != 2 || branchIsNull.Count(b => b) != 1)
        {
            throw new AvroFormatException($"only [null, T] unions are supported (got {branches.Count} branches)");
        }

        var nullIdx = branchIsNull[0] ? 0 : 1;
        AvroSchema nonNull = branches[1 - nullIdx];
        return new AvroUnion(nonNull, nullIdx);
    }

    private static AvroSchema ReadObjectSchema(ref Utf8JsonReader reader)
    {
        string? typeTag = null;
        string? name = null;
        int? size = null;
        List<string>? symbols = null;
        AvroSchema? items = null;
        AvroSchema? values = null;
        List<AvroRecordField>? fields = null;
        string? logicalType = null;
        int? precision = null;
        int? scale = null;
        int? elementId = null;
        int? keyId = null;
        int? valueId = null;
        var sawEndObject = false;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                sawEndObject = true;
                break;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new AvroFormatException($"unexpected token {reader.TokenType} while reading Avro type object");
            }

            var prop = reader.GetString();
            if (!reader.Read())
            {
                throw new AvroFormatException("unexpected end of stream while reading Avro type object property");
            }

            switch (prop)
            {
                case "type":
                    if (reader.TokenType == JsonTokenType.String)
                    {
                        typeTag = reader.GetString();
                    }
                    else if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
                    {
                        // {"type": {"type": "..."}} or {"type": [null, ...]} — a wrapped schema. Unwrap and return.
                        AvroSchema inner = ReadSchema(ref reader);
                        // Skip remaining properties of the outer object.
                        SkipRemainingProperties(ref reader);
                        return inner;
                    }
                    else
                    {
                        throw new AvroFormatException($"unexpected token {reader.TokenType} for 'type' property");
                    }

                    break;

                case "name": name = reader.GetString(); break;
                case "size": size = reader.GetInt32(); break;
                case "symbols":
                    symbols = ReadStringArray(ref reader);
                    break;
                case "items":
                    items = ReadSchema(ref reader);
                    break;
                case "values":
                    values = ReadSchema(ref reader);
                    break;
                case "fields":
                    fields = ReadRecordFields(ref reader);
                    break;
                case "logicalType": logicalType = reader.GetString(); break;
                case "precision": precision = reader.GetInt32(); break;
                case "scale": scale = reader.GetInt32(); break;
                case "element-id": elementId = reader.GetInt32(); break;
                case "key-id": keyId = reader.GetInt32(); break;
                case "value-id": valueId = reader.GetInt32(); break;
                case "aliases":
                    // Aliases are not supported but we tolerate their presence by skipping.
                    reader.Skip();
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        if (!sawEndObject)
        {
            throw new AvroFormatException("unexpected end of stream while reading Avro type object");
        }

        if (typeTag is null)
        {
            throw new AvroFormatException("Avro type object is missing 'type'");
        }

        return BuildFromTag(typeTag, name, size, symbols, items, values, fields, logicalType, precision, scale, elementId, keyId, valueId);
    }

    private static void SkipRemainingProperties(ref Utf8JsonReader reader)
    {
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return;
            }

            if (reader.TokenType == JsonTokenType.PropertyName)
            {
                if (!reader.Read())
                {
                    throw new AvroFormatException("unexpected end of stream while skipping Avro type object property");
                }

                reader.Skip();
            }
        }

        throw new AvroFormatException("unexpected end of stream while skipping Avro type object");
    }

    private static AvroSchema BuildFromTag(
        string typeTag,
        string? name,
        int? size,
        List<string>? symbols,
        AvroSchema? items,
        AvroSchema? values,
        List<AvroRecordField>? fields,
        string? logicalType,
        int? precision,
        int? scale,
        int? elementId,
        int? keyId,
        int? valueId)
    {
        switch (typeTag)
        {
            case "record":
                if (name is null || fields is null)
                {
                    throw new AvroFormatException("record schema requires 'name' and 'fields'");
                }

                return new AvroRecord(name, fields);

            case "array":
                if (items is null)
                {
                    throw new AvroFormatException("array schema requires 'items'");
                }

                return new AvroArray(items) { ElementId = elementId };

            case "map":
                if (values is null)
                {
                    throw new AvroFormatException("map schema requires 'values'");
                }

                return new AvroMap(values) { KeyId = keyId, ValueId = valueId };

            case "fixed":
                if (name is null || size is null)
                {
                    throw new AvroFormatException("fixed schema requires 'name' and 'size'");
                }

                if (size <= 0)
                {
                    throw new AvroFormatException($"fixed schema size must be positive, got {size}");
                }

                return ApplyLogicalType(new AvroFixed(name, size.Value), logicalType, precision, scale);

            case "enum":
                if (name is null || symbols is null)
                {
                    throw new AvroFormatException("enum schema requires 'name' and 'symbols'");
                }

                return new AvroEnum(name, symbols);

            default:
                // Primitive type encoded as object (e.g. {"type": "long", "logicalType": "timestamp-micros"}).
                AvroSchema prim = ParsePrimitiveName(typeTag);
                return ApplyLogicalType(prim, logicalType, precision, scale);
        }
    }

    private static AvroSchema ApplyLogicalType(AvroSchema schema, string? logicalType, int? precision, int? scale)
    {
        if (logicalType is null)
        {
            return schema;
        }

        AvroLogicalType kind = logicalType switch
        {
            "decimal" => AvroLogicalType.Decimal,
            "date" => AvroLogicalType.Date,
            "time-millis" => AvroLogicalType.TimeMillis,
            "time-micros" => AvroLogicalType.TimeMicros,
            "timestamp-millis" => AvroLogicalType.TimestampMillis,
            "timestamp-micros" => AvroLogicalType.TimestampMicros,
            "uuid" => AvroLogicalType.Uuid,
            _ => AvroLogicalType.None, // unknown logical types degrade to the underlying primitive
        };

        if (kind == AvroLogicalType.None || !IsLogicalTypeCompatible(schema, kind))
        {
            return schema;
        }

        if (kind == AvroLogicalType.Decimal)
        {
            if (precision is null or <= 0)
            {
                throw new AvroFormatException("decimal logical type requires positive 'precision'");
            }

            if (scale is < 0 || scale > precision)
            {
                throw new AvroFormatException($"decimal logical type scale {scale} must be between 0 and precision {precision}");
            }
        }

        return schema switch
        {
            AvroPrimitive p => new AvroPrimitive(p.Kind)
            {
                LogicalType = kind,
                DecimalPrecision = precision ?? 0,
                DecimalScale = scale ?? 0,
            },
            AvroFixed f => new AvroFixed(f.Name, f.Size)
            {
                LogicalType = kind,
                DecimalPrecision = precision ?? 0,
                DecimalScale = scale ?? 0,
            },
            _ => schema,
        };
    }

    private static bool IsLogicalTypeCompatible(AvroSchema schema, AvroLogicalType logicalType)
    {
        return logicalType switch
        {
            AvroLogicalType.Decimal => schema is AvroPrimitive { Kind: AvroPrimitiveKind.Bytes } or AvroFixed,
            AvroLogicalType.Date => schema is AvroPrimitive { Kind: AvroPrimitiveKind.Int },
            AvroLogicalType.TimeMillis => schema is AvroPrimitive { Kind: AvroPrimitiveKind.Int },
            AvroLogicalType.TimeMicros => schema is AvroPrimitive { Kind: AvroPrimitiveKind.Long },
            AvroLogicalType.TimestampMillis => schema is AvroPrimitive { Kind: AvroPrimitiveKind.Long },
            AvroLogicalType.TimestampMicros => schema is AvroPrimitive { Kind: AvroPrimitiveKind.Long },
            AvroLogicalType.Uuid => schema is AvroPrimitive { Kind: AvroPrimitiveKind.String } or AvroFixed { Size: 16 },
            _ => false,
        };
    }

    private static List<string> ReadStringArray(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new AvroFormatException($"expected array, got {reader.TokenType}");
        }

        var list = new List<string>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                return list;
            }

            if (reader.TokenType != JsonTokenType.String)
            {
                throw new AvroFormatException($"expected string in array, got {reader.TokenType}");
            }

            list.Add(reader.GetString()!);
        }

        throw new AvroFormatException("unexpected end of stream while reading string array");
    }

    private static List<AvroRecordField> ReadRecordFields(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new AvroFormatException($"expected array for 'fields', got {reader.TokenType}");
        }

        var list = new List<AvroRecordField>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                return list;
            }

            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new AvroFormatException($"expected field object, got {reader.TokenType}");
            }

            list.Add(ReadRecordField(ref reader));
        }

        throw new AvroFormatException("unexpected end of stream while reading record fields");
    }

    private static AvroRecordField ReadRecordField(ref Utf8JsonReader reader)
    {
        string? name = null;
        AvroSchema? schema = null;
        int? fieldId = null;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                if (name is null || schema is null)
                {
                    throw new AvroFormatException("record field requires 'name' and 'type'");
                }

                return new AvroRecordField(name, schema, fieldId);
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new AvroFormatException($"unexpected token {reader.TokenType} while reading field");
            }

            var prop = reader.GetString();
            if (!reader.Read())
            {
                throw new AvroFormatException("unexpected end of stream while reading record field property");
            }

            switch (prop)
            {
                case "name": name = reader.GetString(); break;
                case "type": schema = ReadSchema(ref reader); break;
                case "field-id": fieldId = reader.GetInt32(); break;
                case "doc":
                case "default":
                case "order":
                case "aliases":
                case "adjust-to-utc":
                    reader.Skip();
                    break;
                default:
                    // Tolerate unknown keys on fields (writers add metadata such as "field-id" before it was standard).
                    if (prop is not null && prop.EndsWith("-id", StringComparison.Ordinal) && reader.TokenType == JsonTokenType.Number)
                    {
                        // Try to capture any "*-id" property the writer attached; we already pulled the most common one.
                        _ = reader.GetInt32();
                    }
                    else
                    {
                        reader.Skip();
                    }

                    break;
            }
        }

        throw new AvroFormatException("unexpected end of stream while reading record field");
    }
}
