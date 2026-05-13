using System.Diagnostics.CodeAnalysis;

namespace IcebergSharp.Types;

/// <summary>
/// Discriminator for every Iceberg type. Mirrors the type tags used in the
/// Iceberg spec (https://iceberg.apache.org/spec/#schemas-and-data-types) —
/// member names intentionally match the spec wire form.
/// </summary>
[SuppressMessage("Naming", "CA1720:Identifiers should not contain type names", Justification = "Members mirror Iceberg spec type tags exactly.")]
public enum TypeId
{
    Boolean,
    Int,
    Long,
    Float,
    Double,
    Date,
    Time,
    Timestamp,
    TimestampTz,
    String,
    Uuid,
    Fixed,
    Binary,
    Decimal,
    Struct,
    List,
    Map,
}
