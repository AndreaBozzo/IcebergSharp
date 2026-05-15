using IcebergSharp.Avro.Internal.Schema;
using Shouldly;
using Xunit;

namespace IcebergSharp.Tests.Avro;

public sealed class AvroSchemaParserTests
{
    [Theory]
    [InlineData("\"int\"", (int)AvroPrimitiveKind.Int)]
    [InlineData("\"long\"", (int)AvroPrimitiveKind.Long)]
    [InlineData("\"string\"", (int)AvroPrimitiveKind.String)]
    [InlineData("\"boolean\"", (int)AvroPrimitiveKind.Boolean)]
    [InlineData("\"bytes\"", (int)AvroPrimitiveKind.Bytes)]
    [InlineData("\"float\"", (int)AvroPrimitiveKind.Float)]
    [InlineData("\"double\"", (int)AvroPrimitiveKind.Double)]
    public void ParsePrimitiveString(string json, int expectedKind)
    {
        var schema = (AvroPrimitive)AvroSchemaParser.Parse(json);
        ((int)schema.Kind).ShouldBe(expectedKind);
    }

    [Fact]
    public void ParseNullTUnionCarriesNonNullBranch()
    {
        var schema = (AvroUnion)AvroSchemaParser.Parse("""[ "null", "long" ]""");
        schema.NullBranchIndex.ShouldBe(0);
        schema.NonNullBranchIndex.ShouldBe(1);
        ((AvroPrimitive)schema.NonNull).Kind.ShouldBe(AvroPrimitiveKind.Long);
    }

    [Fact]
    public void ParseTNullUnionRecordsBranchIndex()
    {
        var schema = (AvroUnion)AvroSchemaParser.Parse("""[ "long", "null" ]""");
        schema.NullBranchIndex.ShouldBe(1);
        schema.NonNullBranchIndex.ShouldBe(0);
    }

    [Fact]
    public void ParseRejectsThreeBranchUnion()
    {
        Should.Throw<Exception>(() => AvroSchemaParser.Parse("""[ "null", "long", "string" ]"""));
    }

    [Fact]
    public void ParseRejectsUnionWithoutNull()
    {
        Should.Throw<Exception>(() => AvroSchemaParser.Parse("""[ "long", "string" ]"""));
    }

    [Fact]
    public void ParseRejectsTruncatedUnion()
    {
        Should.Throw<Exception>(() => AvroSchemaParser.Parse("""[ "null", "long" """));
    }

    [Fact]
    public void ParseRejectsTruncatedObject()
    {
        Should.Throw<Exception>(() => AvroSchemaParser.Parse("""{ "type": "long" """));
    }

    [Fact]
    public void ParseRecordWithFieldIds()
    {
        const string Json = """
        {
          "type": "record",
          "name": "manifest_file",
          "fields": [
            { "name": "manifest_path", "type": "string", "field-id": 500 },
            { "name": "manifest_length", "type": "long", "field-id": 501 }
          ]
        }
        """;

        var schema = (AvroRecord)AvroSchemaParser.Parse(Json);
        schema.Name.ShouldBe("manifest_file");
        schema.Fields.Count.ShouldBe(2);
        schema.Fields[0].Name.ShouldBe("manifest_path");
        schema.Fields[0].FieldId.ShouldBe(500);
        schema.Fields[1].FieldId.ShouldBe(501);
    }

    [Fact]
    public void ParseArrayCarriesElementId()
    {
        const string Json = """
        { "type": "array", "items": "long", "element-id": 132 }
        """;

        var schema = (AvroArray)AvroSchemaParser.Parse(Json);
        schema.ElementId.ShouldBe(132);
        ((AvroPrimitive)schema.Items).Kind.ShouldBe(AvroPrimitiveKind.Long);
    }

    [Fact]
    public void ParseFixedWithDecimalLogicalType()
    {
        const string Json = """
        { "type": "fixed", "name": "decimal_5_2", "size": 8, "logicalType": "decimal", "precision": 5, "scale": 2 }
        """;

        var schema = (AvroFixed)AvroSchemaParser.Parse(Json);
        schema.Size.ShouldBe(8);
        schema.LogicalType.ShouldBe(AvroLogicalType.Decimal);
        schema.DecimalPrecision.ShouldBe(5);
        schema.DecimalScale.ShouldBe(2);
    }

    [Fact]
    public void ParseRejectsDecimalLogicalTypeWithoutPrecision()
    {
        const string Json = """
        { "type": "bytes", "logicalType": "decimal", "scale": 2 }
        """;

        Should.Throw<Exception>(() => AvroSchemaParser.Parse(Json));
    }

    [Fact]
    public void ParseRejectsNonPositiveFixedSize()
    {
        const string Json = """
        { "type": "fixed", "name": "empty", "size": 0 }
        """;

        Should.Throw<Exception>(() => AvroSchemaParser.Parse(Json));
    }

    [Fact]
    public void ParseTimestampMicrosLogicalType()
    {
        const string Json = """
        { "type": "long", "logicalType": "timestamp-micros" }
        """;

        var schema = (AvroPrimitive)AvroSchemaParser.Parse(Json);
        schema.Kind.ShouldBe(AvroPrimitiveKind.Long);
        schema.LogicalType.ShouldBe(AvroLogicalType.TimestampMicros);
    }

    [Fact]
    public void ParseIgnoresLogicalTypeOnWrongPhysicalType()
    {
        const string Json = """
        { "type": "long", "logicalType": "uuid" }
        """;

        var schema = (AvroPrimitive)AvroSchemaParser.Parse(Json);
        schema.Kind.ShouldBe(AvroPrimitiveKind.Long);
        schema.LogicalType.ShouldBe(AvroLogicalType.None);
    }

    [Fact]
    public void ParseRealManifestListV2Schema()
    {
        // A trimmed-down but spec-shape-faithful v2 manifest_list schema.
        const string Json = """
        {
          "type": "record",
          "name": "manifest_file",
          "fields": [
            { "name": "manifest_path", "type": "string", "field-id": 500 },
            { "name": "manifest_length", "type": "long", "field-id": 501 },
            { "name": "partition_spec_id", "type": "int", "field-id": 502 },
            { "name": "content", "type": "int", "field-id": 517 },
            { "name": "sequence_number", "type": "long", "field-id": 515 },
            { "name": "min_sequence_number", "type": "long", "field-id": 516 },
            { "name": "added_snapshot_id", "type": "long", "field-id": 503 },
            { "name": "added_data_files_count", "type": "int", "field-id": 504 },
            { "name": "existing_data_files_count", "type": "int", "field-id": 505 },
            { "name": "deleted_data_files_count", "type": "int", "field-id": 506 },
            { "name": "added_rows_count", "type": "long", "field-id": 512 },
            { "name": "existing_rows_count", "type": "long", "field-id": 513 },
            { "name": "deleted_rows_count", "type": "long", "field-id": 514 }
          ]
        }
        """;

        var schema = (AvroRecord)AvroSchemaParser.Parse(Json);
        schema.Fields.Count.ShouldBe(13);
        // pick a few to sanity check
        schema.Fields[0].FieldId.ShouldBe(500);
        schema.Fields[3].FieldId.ShouldBe(517); // content
        schema.Fields[4].FieldId.ShouldBe(515); // sequence_number
    }
}
