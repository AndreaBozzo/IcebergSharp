namespace IcebergSharp.Types;

/// <summary>
/// Visitor over the Iceberg type hierarchy. Implementations get one method per
/// concrete type and a compiler-checked exhaustive switch as new variants are added.
/// </summary>
public interface ITypeVisitor<out T>
{
    T VisitBoolean(BooleanType type);
    T VisitInt(IntType type);
    T VisitLong(LongType type);
    T VisitFloat(FloatType type);
    T VisitDouble(DoubleType type);
    T VisitDate(DateType type);
    T VisitTime(TimeType type);
    T VisitTimestamp(TimestampType type);
    T VisitTimestampTz(TimestampTzType type);
    T VisitString(StringType type);
    T VisitUuid(UuidType type);
    T VisitFixed(FixedType type);
    T VisitBinary(BinaryType type);
    T VisitDecimal(DecimalType type);
    T VisitStruct(StructType type);
    T VisitList(ListType type);
    T VisitMap(MapType type);
}
