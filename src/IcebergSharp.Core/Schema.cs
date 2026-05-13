using IcebergSharp.Types;

namespace IcebergSharp;

/// <summary>
/// An Iceberg schema — a versioned top-level <see cref="StructType"/> with an id and
/// optional set of identifier-field ids (the equivalent of a primary key).
/// </summary>
public sealed class Schema : IEquatable<Schema>
{
    public int SchemaId { get; }
    public StructType Struct { get; }
    public IReadOnlyList<int> IdentifierFieldIds { get; }

    public Schema(int schemaId, StructType @struct, IReadOnlyList<int>? identifierFieldIds = null)
    {
        ArgumentNullException.ThrowIfNull(@struct);

        SchemaId = schemaId;
        Struct = @struct;
        IdentifierFieldIds = identifierFieldIds ?? [];

        foreach (var id in IdentifierFieldIds)
        {
            if (@struct.FieldById(id) is null)
            {
                throw new ArgumentException($"identifier field id {id} not present in schema", nameof(identifierFieldIds));
            }
        }
    }

    public Schema(int schemaId, IEnumerable<NestedField> fields, IReadOnlyList<int>? identifierFieldIds = null)
        : this(schemaId, new StructType(fields), identifierFieldIds) { }

    public IReadOnlyList<NestedField> Fields => Struct.Fields;

    public NestedField? FindField(int id) => Struct.FieldById(id);

    public NestedField? FindField(string name) => Struct.FieldByName(name);

    public bool Equals(Schema? other)
        => other is not null
        && SchemaId == other.SchemaId
        && Struct.Equals(other.Struct)
        && IdentifierFieldIds.SequenceEqual(other.IdentifierFieldIds);

    public override bool Equals(object? obj) => Equals(obj as Schema);

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(SchemaId);
        hc.Add(Struct);
        foreach (var id in IdentifierFieldIds)
        {
            hc.Add(id);
        }

        return hc.ToHashCode();
    }

    public override string ToString() => $"schema {SchemaId}: {Struct}";
}
