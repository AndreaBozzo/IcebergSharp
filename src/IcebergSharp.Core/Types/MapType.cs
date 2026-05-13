namespace IcebergSharp.Types;

/// <summary>
/// Iceberg map type. Both key and value are modelled as <see cref="NestedField"/>
/// to carry stable ids; per spec the key is always required.
/// </summary>
public sealed class MapType : IcebergType
{
    public NestedField Key { get; }
    public NestedField Value { get; }

    public MapType(NestedField key, NestedField value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);

        if (!key.Required)
        {
            throw new ArgumentException("map key must be required", nameof(key));
        }

        Key = key;
        Value = value;
    }

    public int KeyId => Key.Id;
    public IcebergType KeyType => Key.Type;
    public int ValueId => Value.Id;
    public IcebergType ValueType => Value.Type;
    public bool ValueRequired => Value.Required;

    public override TypeId TypeId => TypeId.Map;
    public override bool IsPrimitive => false;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitMap(this);

    public override string ToString() => $"map<{Key.Type}, {Value.Type}>";

    public override bool Equals(IcebergType? other)
        => other is MapType m && m.Key.Equals(Key) && m.Value.Equals(Value);

    public override int GetHashCode() => HashCode.Combine(TypeId.Map, Key, Value);
}
