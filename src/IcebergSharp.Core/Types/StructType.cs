using System.Collections.ObjectModel;

namespace IcebergSharp.Types;

/// <summary>
/// Ordered tuple of named, typed, id-tagged fields. Equivalent to Iceberg
/// <c>struct</c>. Field ids must be unique within a struct.
/// </summary>
public sealed class StructType : IcebergType
{
    private readonly NestedField[] _fields;
    private readonly Dictionary<int, int> _indexById;
    private readonly Dictionary<string, int> _indexByName;

    public StructType(IEnumerable<NestedField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        _fields = [.. fields];
        _indexById = new Dictionary<int, int>(_fields.Length);
        _indexByName = new Dictionary<string, int>(_fields.Length, StringComparer.Ordinal);

        for (var i = 0; i < _fields.Length; i++)
        {
            NestedField f = _fields[i];
            if (!_indexById.TryAdd(f.Id, i))
            {
                throw new ArgumentException($"duplicate field id {f.Id} in struct", nameof(fields));
            }

            if (!_indexByName.TryAdd(f.Name, i))
            {
                throw new ArgumentException($"duplicate field name '{f.Name}' in struct", nameof(fields));
            }
        }

        Fields = new ReadOnlyCollection<NestedField>(_fields);
    }

    public IReadOnlyList<NestedField> Fields { get; }

    public override TypeId TypeId => TypeId.Struct;
    public override bool IsPrimitive => false;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitStruct(this);

    public NestedField? FieldById(int id)
        => _indexById.TryGetValue(id, out var i) ? _fields[i] : null;

    public NestedField? FieldByName(string name)
        => _indexByName.TryGetValue(name, out var i) ? _fields[i] : null;

    public override string ToString() => $"struct<{string.Join(", ", _fields.Select(f => $"{f.Id}: {f.Name}: {(f.Required ? "required" : "optional")} {f.Type}"))}>";

    public override bool Equals(IcebergType? other)
    {
        if (other is not StructType s || s._fields.Length != _fields.Length)
        {
            return false;
        }

        for (var i = 0; i < _fields.Length; i++)
        {
            if (!_fields[i].Equals(s._fields[i]))
            {
                return false;
            }
        }

        return true;
    }

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(TypeId.Struct);
        foreach (NestedField f in _fields)
        {
            hc.Add(f);
        }

        return hc.ToHashCode();
    }
}
