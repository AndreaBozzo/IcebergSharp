using System.Globalization;

namespace IcebergSharp.Types;

public sealed class BooleanType : IcebergType
{
    public static BooleanType Instance { get; } = new();
    private BooleanType() { }
    public override TypeId TypeId => TypeId.Boolean;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitBoolean(this);
    public override string ToString() => "boolean";
    public override bool Equals(IcebergType? other) => other is BooleanType;
    public override int GetHashCode() => (int)TypeId.Boolean;
}

public sealed class IntType : IcebergType
{
    public static IntType Instance { get; } = new();
    private IntType() { }
    public override TypeId TypeId => TypeId.Int;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitInt(this);
    public override string ToString() => "int";
    public override bool Equals(IcebergType? other) => other is IntType;
    public override int GetHashCode() => (int)TypeId.Int;
}

public sealed class LongType : IcebergType
{
    public static LongType Instance { get; } = new();
    private LongType() { }
    public override TypeId TypeId => TypeId.Long;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitLong(this);
    public override string ToString() => "long";
    public override bool Equals(IcebergType? other) => other is LongType;
    public override int GetHashCode() => (int)TypeId.Long;
}

public sealed class FloatType : IcebergType
{
    public static FloatType Instance { get; } = new();
    private FloatType() { }
    public override TypeId TypeId => TypeId.Float;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitFloat(this);
    public override string ToString() => "float";
    public override bool Equals(IcebergType? other) => other is FloatType;
    public override int GetHashCode() => (int)TypeId.Float;
}

public sealed class DoubleType : IcebergType
{
    public static DoubleType Instance { get; } = new();
    private DoubleType() { }
    public override TypeId TypeId => TypeId.Double;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitDouble(this);
    public override string ToString() => "double";
    public override bool Equals(IcebergType? other) => other is DoubleType;
    public override int GetHashCode() => (int)TypeId.Double;
}

public sealed class DateType : IcebergType
{
    public static DateType Instance { get; } = new();
    private DateType() { }
    public override TypeId TypeId => TypeId.Date;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitDate(this);
    public override string ToString() => "date";
    public override bool Equals(IcebergType? other) => other is DateType;
    public override int GetHashCode() => (int)TypeId.Date;
}

public sealed class TimeType : IcebergType
{
    public static TimeType Instance { get; } = new();
    private TimeType() { }
    public override TypeId TypeId => TypeId.Time;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitTime(this);
    public override string ToString() => "time";
    public override bool Equals(IcebergType? other) => other is TimeType;
    public override int GetHashCode() => (int)TypeId.Time;
}

public sealed class TimestampType : IcebergType
{
    public static TimestampType Instance { get; } = new();
    private TimestampType() { }
    public override TypeId TypeId => TypeId.Timestamp;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitTimestamp(this);
    public override string ToString() => "timestamp";
    public override bool Equals(IcebergType? other) => other is TimestampType;
    public override int GetHashCode() => (int)TypeId.Timestamp;
}

public sealed class TimestampTzType : IcebergType
{
    public static TimestampTzType Instance { get; } = new();
    private TimestampTzType() { }
    public override TypeId TypeId => TypeId.TimestampTz;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitTimestampTz(this);
    public override string ToString() => "timestamptz";
    public override bool Equals(IcebergType? other) => other is TimestampTzType;
    public override int GetHashCode() => (int)TypeId.TimestampTz;
}

public sealed class StringType : IcebergType
{
    public static StringType Instance { get; } = new();
    private StringType() { }
    public override TypeId TypeId => TypeId.String;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitString(this);
    public override string ToString() => "string";
    public override bool Equals(IcebergType? other) => other is StringType;
    public override int GetHashCode() => (int)TypeId.String;
}

public sealed class UuidType : IcebergType
{
    public static UuidType Instance { get; } = new();
    private UuidType() { }
    public override TypeId TypeId => TypeId.Uuid;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitUuid(this);
    public override string ToString() => "uuid";
    public override bool Equals(IcebergType? other) => other is UuidType;
    public override int GetHashCode() => (int)TypeId.Uuid;
}

public sealed class BinaryType : IcebergType
{
    public static BinaryType Instance { get; } = new();
    private BinaryType() { }
    public override TypeId TypeId => TypeId.Binary;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitBinary(this);
    public override string ToString() => "binary";
    public override bool Equals(IcebergType? other) => other is BinaryType;
    public override int GetHashCode() => (int)TypeId.Binary;
}

public sealed class FixedType : IcebergType
{
    public int Length { get; }

    public FixedType(int length)
    {
        if (length <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "fixed length must be positive");
        }

        Length = length;
    }

    public override TypeId TypeId => TypeId.Fixed;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitFixed(this);
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"fixed[{Length}]");
    public override bool Equals(IcebergType? other) => other is FixedType f && f.Length == Length;
    public override int GetHashCode() => HashCode.Combine(TypeId.Fixed, Length);
}

public sealed class DecimalType : IcebergType
{
    /// <summary>Max precision allowed by the Iceberg spec.</summary>
    public const int MaxPrecision = 38;

    public int Precision { get; }
    public int Scale { get; }

    public DecimalType(int precision, int scale)
    {
        if (precision is < 1 or > MaxPrecision)
        {
            throw new ArgumentOutOfRangeException(nameof(precision), precision, $"decimal precision must be in [1, {MaxPrecision}]");
        }

        if (scale < 0 || scale > precision)
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "decimal scale must be in [0, precision]");
        }

        Precision = precision;
        Scale = scale;
    }

    public override TypeId TypeId => TypeId.Decimal;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitDecimal(this);
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"decimal({Precision}, {Scale})");
    public override bool Equals(IcebergType? other) => other is DecimalType d && d.Precision == Precision && d.Scale == Scale;
    public override int GetHashCode() => HashCode.Combine(TypeId.Decimal, Precision, Scale);
}
