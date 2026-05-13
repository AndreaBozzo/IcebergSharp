using IcebergSharp.Types;
using Shouldly;
using Xunit;

namespace IcebergSharp.Tests.Types;

public sealed class IcebergTypeStringsTests
{
    [Theory]
    [InlineData("boolean", TypeId.Boolean)]
    [InlineData("int", TypeId.Int)]
    [InlineData("long", TypeId.Long)]
    [InlineData("float", TypeId.Float)]
    [InlineData("double", TypeId.Double)]
    [InlineData("date", TypeId.Date)]
    [InlineData("time", TypeId.Time)]
    [InlineData("timestamp", TypeId.Timestamp)]
    [InlineData("timestamptz", TypeId.TimestampTz)]
    [InlineData("string", TypeId.String)]
    [InlineData("uuid", TypeId.Uuid)]
    [InlineData("binary", TypeId.Binary)]
    public void ParsesAllPrimitiveTags(string text, TypeId expected)
    {
        IcebergType type = IcebergTypeStrings.ParsePrimitive(text);
        type.TypeId.ShouldBe(expected);
        type.ToString().ShouldBe(text);
    }

    [Theory]
    [InlineData("decimal(9, 2)", 9, 2)]
    [InlineData("decimal(38, 0)", 38, 0)]
    [InlineData("decimal(1, 1)", 1, 1)]
    [InlineData("decimal( 18 , 6 )", 18, 6)]
    public void ParsesDecimal(string text, int precision, int scale)
    {
        DecimalType d = IcebergTypeStrings.ParsePrimitive(text).ShouldBeOfType<DecimalType>();
        d.Precision.ShouldBe(precision);
        d.Scale.ShouldBe(scale);
    }

    [Theory]
    [InlineData("fixed[1]", 1)]
    [InlineData("fixed[16]", 16)]
    [InlineData("fixed[1024]", 1024)]
    public void ParsesFixed(string text, int length)
    {
        FixedType f = IcebergTypeStrings.ParsePrimitive(text).ShouldBeOfType<FixedType>();
        f.Length.ShouldBe(length);
    }

    [Theory]
    [InlineData("decimal(0, 0)")]
    [InlineData("decimal(39, 0)")]
    [InlineData("decimal(9, 10)")]
    [InlineData("fixed[0]")]
    [InlineData("fixed[-1]")]
    [InlineData("varchar")]
    [InlineData("decimal()")]
    [InlineData("")]
    public void RejectsInvalidEncodings(string text)
    {
        IcebergTypeStrings.TryParsePrimitive(text, out _).ShouldBeFalse();
        Should.Throw<FormatException>(() => IcebergTypeStrings.ParsePrimitive(text));
    }

    [Fact]
    public void FormatRoundTripsForAllPrimitives()
    {
        IcebergType[] cases =
        [
            BooleanType.Instance, IntType.Instance, LongType.Instance, FloatType.Instance,
            DoubleType.Instance, DateType.Instance, TimeType.Instance, TimestampType.Instance,
            TimestampTzType.Instance, StringType.Instance, UuidType.Instance, BinaryType.Instance,
            new FixedType(12), new DecimalType(20, 4),
        ];

        foreach (IcebergType t in cases)
        {
            IcebergTypeStrings.ParsePrimitive(t.ToString()).ShouldBe(t);
        }
    }
}
