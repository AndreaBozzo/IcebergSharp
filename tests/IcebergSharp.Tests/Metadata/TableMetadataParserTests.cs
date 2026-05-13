using IcebergSharp.Json;
using IcebergSharp.Tests.Fixtures;
using IcebergSharp.Types;
using Shouldly;
using Xunit;

namespace IcebergSharp.Tests.Metadata;

public sealed class TableMetadataParserTests
{
    private static readonly int[] _expectedIdentifierFieldIds = [1];

    [Fact]
    public void MetadataFixtureDirectoryHasTwentyOrMoreEntries()
    {
        // 20+ fixtures covering v1/v2 and a representative slice of the spec.
        var files = FixtureLoader.EnumerateUnder("metadata").ToList();
        files.Count.ShouldBeGreaterThanOrEqualTo(20);
    }

    public static TheoryData<string> AllMetadataFixtures()
    {
        var data = new TheoryData<string>();
        foreach (var f in FixtureLoader.EnumerateUnder("metadata"))
        {
            data.Add(f);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllMetadataFixtures))]
    public void EveryFixtureParses(string fixture)
    {
        var json = FixtureLoader.Load(fixture);
        TableMetadata md = TableMetadataJson.Parse(json);
        md.ShouldNotBeNull();
        md.FormatVersion.ShouldBeInRange(1, 2);
        md.TableUuid.ShouldNotBeNullOrEmpty();
        md.Location.ShouldNotBeNullOrEmpty();
        md.Schemas.Count.ShouldBeGreaterThan(0);
        md.PartitionSpecs.Count.ShouldBeGreaterThan(0);
        md.SortOrders.Count.ShouldBeGreaterThan(0);
        md.CurrentSchema.ShouldNotBeNull();
        md.DefaultSpec.ShouldNotBeNull();
        md.DefaultSortOrder.ShouldNotBeNull();
    }

    [Fact]
    public void V1MinimalHasExpectedShape()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v1-minimal.json"));
        md.FormatVersion.ShouldBe(1);
        md.CurrentSchema.Fields.Count.ShouldBe(2);
        md.CurrentSchema.FindField("id").ShouldNotBeNull().Required.ShouldBeTrue();
        md.CurrentSchema.FindField("data").ShouldNotBeNull().Required.ShouldBeFalse();
        md.DefaultSpec.IsUnpartitioned.ShouldBeTrue();
    }

    [Fact]
    public void V1DecimalTypesPreservePrecisionAndScale()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v1-decimal-types.json"));
        NestedField price = md.CurrentSchema.FindField("price").ShouldNotBeNull();
        DecimalType dec = price.Type.ShouldBeOfType<DecimalType>();
        dec.Precision.ShouldBe(18);
        dec.Scale.ShouldBe(6);

        NestedField qty = md.CurrentSchema.FindField("qty").ShouldNotBeNull();
        qty.Type.ShouldBeOfType<DecimalType>().Precision.ShouldBe(38);
    }

    [Fact]
    public void V1PartitionedIdentitySpec()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v1-partitioned-identity.json"));
        md.DefaultSpec.Fields.Count.ShouldBe(1);
        PartitionField f = md.DefaultSpec.Fields[0];
        f.SourceId.ShouldBe(2);
        f.FieldId.ShouldBe(1000);
        f.Transform.Spec.ShouldBe("identity");
    }

    [Fact]
    public void V1WithSnapshotsExposesCurrentSnapshot()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v1-with-snapshots.json"));
        md.Snapshots.Count.ShouldBe(2);
        md.CurrentSnapshotId.ShouldBe(3055729675574597004L);
        Snapshot current = md.CurrentSnapshot.ShouldNotBeNull();
        current.ParentSnapshotId.ShouldBe(3051729675574597000L);
        current.Operation.ShouldBe("append");
        md.SnapshotLog.Count.ShouldBe(2);
        md.MetadataLog.Count.ShouldBe(1);
    }

    [Fact]
    public void V1NestedStructIsResolvable()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v1-nested-struct.json"));
        NestedField addr = md.CurrentSchema.FindField("address").ShouldNotBeNull();
        StructType st = addr.Type.ShouldBeOfType<StructType>();
        st.Fields.Count.ShouldBe(3);
        st.FieldByName("city").ShouldNotBeNull().Id.ShouldBe(4);
    }

    [Fact]
    public void V1ListOfStructRetainsElementId()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v1-list-of-struct.json"));
        NestedField points = md.CurrentSchema.FindField("points").ShouldNotBeNull();
        ListType lst = points.Type.ShouldBeOfType<ListType>();
        lst.ElementId.ShouldBe(3);
        lst.ElementRequired.ShouldBeTrue();
        lst.ElementType.ShouldBeOfType<StructType>().Fields.Count.ShouldBe(2);
    }

    [Fact]
    public void V1MapTypesParseKeyAndValueIds()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v1-map-types.json"));
        MapType tags = md.CurrentSchema.FindField("tags").ShouldNotBeNull().Type.ShouldBeOfType<MapType>();
        tags.KeyId.ShouldBe(3);
        tags.ValueId.ShouldBe(4);
        tags.ValueRequired.ShouldBeFalse();

        MapType metrics = md.CurrentSchema.FindField("metrics").ShouldNotBeNull().Type.ShouldBeOfType<MapType>();
        metrics.ValueRequired.ShouldBeTrue();
        metrics.ValueType.ShouldBe(DoubleType.Instance);
    }

    [Fact]
    public void V2MinimalDefaultsExposed()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v2-minimal.json"));
        md.FormatVersion.ShouldBe(2);
        md.LastSequenceNumber.ShouldBe(0);
        md.DefaultSpec.IsUnpartitioned.ShouldBeTrue();
        md.DefaultSortOrder.IsUnsorted.ShouldBeTrue();
        md.Refs.ShouldBeEmpty();
        md.CurrentSnapshotId.ShouldBeNull();
        md.CurrentSnapshot.ShouldBeNull();
    }

    [Fact]
    public void V2IdentifierFieldsAreExposed()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v2-with-identifier-fields.json"));
        md.CurrentSchema.IdentifierFieldIds.ShouldBe(_expectedIdentifierFieldIds);
    }

    [Fact]
    public void V2BucketTransformSurfaceSpec()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v2-partitioned-bucket.json"));
        md.DefaultSpec.Fields[0].Transform.Spec.ShouldBe("bucket[16]");
    }

    [Fact]
    public void V2PartitionEvolutionPreservesAllSpecs()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v2-partition-evolution.json"));
        md.PartitionSpecs.Count.ShouldBe(2);
        md.DefaultSpecId.ShouldBe(1);
        md.DefaultSpec.Fields.Count.ShouldBe(2);
        md.DefaultSpec.Fields[0].Transform.Spec.ShouldBe("day");
        md.DefaultSpec.Fields[1].Transform.Spec.ShouldBe("identity");
    }

    [Fact]
    public void V2SchemaEvolutionPicksCurrentSchema()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v2-schema-evolution.json"));
        md.Schemas.Count.ShouldBe(2);
        md.CurrentSchemaId.ShouldBe(1);
        md.CurrentSchema.Fields.Count.ShouldBe(4);
        NestedField deleted = md.CurrentSchema.FindField("deleted").ShouldNotBeNull();
        deleted.InitialDefault.ShouldBe("false");
        deleted.WriteDefault.ShouldBe("false");
    }

    [Fact]
    public void V2SnapshotsAndRefsAreExposed()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v2-snapshots-and-refs.json"));
        md.Snapshots.Count.ShouldBe(2);
        md.Refs.Count.ShouldBe(2);
        md.Refs["main"].IsBranch.ShouldBeTrue();
        md.Refs["main"].MinSnapshotsToKeep.ShouldBe(5);
        md.Refs["v1.0-release"].IsTag.ShouldBeTrue();
        md.CurrentSnapshot.ShouldNotBeNull().SequenceNumber.ShouldBe(2L);
    }

    [Fact]
    public void V2SortOrderParsesDirectionAndNullOrder()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v2-sort-order.json"));
        SortOrder so = md.DefaultSortOrder;
        so.Fields.Count.ShouldBe(2);
        so.Fields[0].Direction.ShouldBe(SortDirection.Descending);
        so.Fields[0].NullOrder.ShouldBe(NullOrder.NullsLast);
        so.Fields[1].Direction.ShouldBe(SortDirection.Ascending);
        so.Fields[1].NullOrder.ShouldBe(NullOrder.NullsFirst);
    }

    [Fact]
    public void V2TruncateTransform()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v2-truncate-transform.json"));
        md.DefaultSpec.Fields[0].Transform.Spec.ShouldBe("truncate[10]");
    }

    [Fact]
    public void V2DeeplyNestedTypeTreeIsPreserved()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v2-deeply-nested.json"));
        NestedField events = md.CurrentSchema.FindField("events").ShouldNotBeNull();
        ListType list = events.Type.ShouldBeOfType<ListType>();
        StructType st = list.ElementType.ShouldBeOfType<StructType>();
        NestedField attrs = st.FieldByName("attrs").ShouldNotBeNull();
        MapType map = attrs.Type.ShouldBeOfType<MapType>();
        map.ValueType.ShouldBeOfType<ListType>().ElementType.ShouldBe(StringType.Instance);
    }

    [Fact]
    public void V2AllPrimitivesPresent()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v2-all-primitive-types.json"));
        md.CurrentSchema.Fields.Count.ShouldBe(13);
        md.CurrentSchema.FindField("c_dec").ShouldNotBeNull().Type.ShouldBeOfType<DecimalType>().Precision.ShouldBe(20);
    }

    [Fact]
    public void V2PropertiesArePreserved()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v2-with-properties.json"));
        md.Properties.Count.ShouldBe(5);
        md.Properties["write.parquet.compression-codec"].ShouldBe("zstd");
        md.Properties["owner"].ShouldBe("data-platform");
    }

    [Fact]
    public void V2VoidTransformIsRecognised()
    {
        TableMetadata md = TableMetadataJson.Parse(FixtureLoader.Load("metadata/v2-void-transform.json"));
        md.DefaultSpec.Fields[0].Transform.Spec.ShouldBe("void");
    }

    [Theory]
    [MemberData(nameof(AllMetadataFixtures))]
    public void RoundTripsThroughSerializer(string fixture)
    {
        TableMetadata first = TableMetadataJson.Parse(FixtureLoader.Load(fixture));
        var canonical = TableMetadataJson.Serialize(first);
        TableMetadata second = TableMetadataJson.Parse(canonical);
        var rewritten = TableMetadataJson.Serialize(second);

        rewritten.ShouldBe(canonical);
        second.CurrentSchema.Struct.ShouldBe(first.CurrentSchema.Struct);
        second.DefaultSpec.ShouldBe(first.DefaultSpec);
        second.DefaultSortOrder.ShouldBe(first.DefaultSortOrder);
        second.Snapshots.Count.ShouldBe(first.Snapshots.Count);
        second.Refs.Count.ShouldBe(first.Refs.Count);
    }

    [Fact]
    public void UnknownFormatVersionRejected()
    {
        // Minimal v3 metadata — should fail because we only support 1 and 2.
        var json = """
        {
          "format-version": 3,
          "table-uuid": "00000000-0000-0000-0000-000000000099",
          "location": "s3://x",
          "last-updated-ms": 0,
          "last-column-id": 0,
          "schemas": [{ "type": "struct", "schema-id": 0, "fields": [] }],
          "current-schema-id": 0
        }
        """;
        Should.Throw<System.Text.Json.JsonException>(() => TableMetadataJson.Parse(json));
    }

    [Fact]
    public void MissingPartitionSpecsStillHonorExplicitDefaultSpecId()
    {
        var json = """
        {
          "format-version": 2,
          "table-uuid": "00000000-0000-0000-0000-000000000123",
          "location": "s3://warehouse/db/table",
          "last-updated-ms": 0,
          "last-column-id": 1,
          "schemas": [
            {
              "type": "struct",
              "schema-id": 0,
              "fields": [
                { "id": 1, "name": "id", "required": true, "type": "long" }
              ]
            }
          ],
          "current-schema-id": 0,
          "default-spec-id": 7
        }
        """;

        TableMetadata md = TableMetadataJson.Parse(json);
        md.DefaultSpecId.ShouldBe(7);
        md.DefaultSpec.SpecId.ShouldBe(7);
        md.DefaultSpec.IsUnpartitioned.ShouldBeTrue();
    }

    [Fact]
    public void ConstructorDefensivelyCopiesCollections()
    {
        List<Schema> schemas = [new Schema(0, [new NestedField(1, "id", required: true, LongType.Instance)])];
        List<PartitionSpec> specs = [new PartitionSpec(0, [])];
        List<SortOrder> orders = [new SortOrder(0, [])];
        Dictionary<string, string> properties = new(StringComparer.Ordinal) { ["owner"] = "alice" };
        Dictionary<string, SnapshotRef> refs = new(StringComparer.Ordinal)
        {
            ["main"] = new SnapshotRef(1, "branch", 1, 2, 3),
        };

        TableMetadata metadata = new(
            formatVersion: 2,
            tableUuid: "00000000-0000-0000-0000-000000000124",
            location: "s3://warehouse/db/table",
            lastSequenceNumber: 0,
            lastUpdatedMs: 0,
            lastColumnId: 1,
            currentSchemaId: 0,
            schemas: schemas,
            defaultSpecId: 0,
            partitionSpecs: specs,
            lastPartitionId: 999,
            defaultSortOrderId: 0,
            sortOrders: orders,
            properties: properties,
            currentSnapshotId: null,
            snapshots: [],
            snapshotLog: [],
            metadataLog: [],
            refs: refs);

        schemas.Add(new Schema(1, []));
        specs.Add(new PartitionSpec(1, []));
        orders.Add(new SortOrder(1, []));
        properties["owner"] = "bob";
        refs["tag"] = new SnapshotRef(2, "tag", null, null, null);

        metadata.Schemas.Count.ShouldBe(1);
        metadata.PartitionSpecs.Count.ShouldBe(1);
        metadata.SortOrders.Count.ShouldBe(1);
        metadata.Properties["owner"].ShouldBe("alice");
        metadata.Refs.Count.ShouldBe(1);
    }
}
