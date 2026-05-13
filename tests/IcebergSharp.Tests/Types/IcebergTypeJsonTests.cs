using IcebergSharp.Json;
using IcebergSharp.Tests.Fixtures;
using IcebergSharp.Types;
using Shouldly;
using Xunit;

namespace IcebergSharp.Tests.Types;

public sealed class IcebergTypeJsonTests
{
    [Fact]
    public void TypesFixtureDirectoryHasExpectedFiles()
    {
        var files = FixtureLoader.EnumerateUnder("types").ToList();
        // 8 primitive variants + 5 nested variants. If this drops below 12 something
        // accidentally fell out of the embedded set.
        files.Count.ShouldBeGreaterThanOrEqualTo(12);
        files.ShouldContain("types/primitive-int.json");
        files.ShouldContain("types/nested-struct.json");
        files.ShouldContain("types/nested-map-string-list.json");
    }

    [Theory]
    [InlineData("types/primitive-int.json", TypeId.Int)]
    [InlineData("types/primitive-long.json", TypeId.Long)]
    [InlineData("types/primitive-boolean.json", TypeId.Boolean)]
    [InlineData("types/primitive-string.json", TypeId.String)]
    [InlineData("types/primitive-uuid.json", TypeId.Uuid)]
    [InlineData("types/primitive-timestamptz.json", TypeId.TimestampTz)]
    [InlineData("types/primitive-decimal.json", TypeId.Decimal)]
    [InlineData("types/primitive-fixed.json", TypeId.Fixed)]
    public void ParsesPrimitiveFixtures(string fixture, TypeId expected)
    {
        var json = FixtureLoader.Load(fixture);
        IcebergType type = TableMetadataJson.ParseType(json);
        type.TypeId.ShouldBe(expected);
    }

    [Fact]
    public void ParsesNestedStruct()
    {
        var json = FixtureLoader.Load("types/nested-struct.json");
        StructType s = TableMetadataJson.ParseType(json).ShouldBeOfType<StructType>();
        s.Fields.Count.ShouldBe(2);
        s.Fields[0].Id.ShouldBe(1);
        s.Fields[0].Name.ShouldBe("id");
        s.Fields[0].Required.ShouldBeTrue();
        s.Fields[0].Type.ShouldBe(LongType.Instance);

        s.Fields[1].Id.ShouldBe(2);
        s.Fields[1].Required.ShouldBeFalse();
        s.Fields[1].Doc.ShouldBe("human name");
    }

    [Fact]
    public void ParsesListOfStruct()
    {
        var json = FixtureLoader.Load("types/nested-list-of-struct.json");
        ListType l = TableMetadataJson.ParseType(json).ShouldBeOfType<ListType>();
        l.ElementId.ShouldBe(10);
        l.ElementRequired.ShouldBeTrue();
        StructType elem = l.ElementType.ShouldBeOfType<StructType>();
        elem.Fields.Count.ShouldBe(2);
        elem.Fields[0].Name.ShouldBe("x");
        elem.Fields[1].Name.ShouldBe("y");
    }

    [Fact]
    public void ParsesMapOfStringToList()
    {
        var json = FixtureLoader.Load("types/nested-map-string-list.json");
        MapType m = TableMetadataJson.ParseType(json).ShouldBeOfType<MapType>();
        m.KeyId.ShouldBe(20);
        m.KeyType.ShouldBe(StringType.Instance);
        m.ValueId.ShouldBe(21);
        m.ValueRequired.ShouldBeFalse();
        ListType inner = m.ValueType.ShouldBeOfType<ListType>();
        inner.ElementType.ShouldBe(LongType.Instance);
    }

    [Theory]
    [InlineData("types/primitive-int.json")]
    [InlineData("types/primitive-decimal.json")]
    [InlineData("types/primitive-fixed.json")]
    [InlineData("types/nested-struct.json")]
    [InlineData("types/nested-list-of-string.json")]
    [InlineData("types/nested-list-of-struct.json")]
    [InlineData("types/nested-map-int-string.json")]
    [InlineData("types/nested-map-string-list.json")]
    public void RoundTripsThroughSerializer(string fixture)
    {
        var json = FixtureLoader.Load(fixture);
        IcebergType original = TableMetadataJson.ParseType(json);
        var written = TableMetadataJson.SerializeType(original);
        IcebergType reparsed = TableMetadataJson.ParseType(written);
        reparsed.ShouldBe(original);
        TableMetadataJson.SerializeType(reparsed).ShouldBe(written);
    }

    [Fact]
    public void ParseTypeRejectsTrailingJsonContent()
    {
        const string json = "\"int\" true";

        Should.Throw<System.Text.Json.JsonException>(() => TableMetadataJson.ParseType(json));
    }

    [Fact]
    public void ParsesListWithoutElementMetadataUsingDefaultValues()
    {
        var json = """
        {
          "type": "list",
          "element": "string"
        }
        """;

        ListType list = TableMetadataJson.ParseType(json).ShouldBeOfType<ListType>();
        list.ElementId.ShouldBe(0);
        list.ElementRequired.ShouldBeFalse();
        list.ElementType.ShouldBe(StringType.Instance);

        var written = TableMetadataJson.SerializeType(list);
        written.ShouldContain("\"element-id\":0");
        written.ShouldContain("\"element-required\":false");
    }
}
