namespace IcebergSharp.Types;

/// <summary>
/// Base class for every Iceberg type. Primitive types are represented by sealed
/// subclasses with cached singleton instances; nested types (struct, list, map)
/// carry structural payload.
/// </summary>
public abstract class IcebergType : IEquatable<IcebergType>
{
    private protected IcebergType() { }

    public abstract TypeId TypeId { get; }

    /// <summary>True for primitive (non-nested) types.</summary>
    public virtual bool IsPrimitive => true;

    public abstract T Accept<T>(ITypeVisitor<T> visitor);

    /// <summary>
    /// Returns the Iceberg spec type string, e.g. <c>int</c>, <c>decimal(9, 2)</c>,
    /// <c>fixed[16]</c>. Nested types fall back to <c>struct</c>/<c>list</c>/<c>map</c>;
    /// their full JSON encoding lives on the nested subclasses.
    /// </summary>
    public abstract override string ToString();

    public abstract bool Equals(IcebergType? other);

    public sealed override bool Equals(object? obj) => Equals(obj as IcebergType);

    public abstract override int GetHashCode();

    public static bool operator ==(IcebergType? a, IcebergType? b)
        => a is null ? b is null : a.Equals(b);

    public static bool operator !=(IcebergType? a, IcebergType? b) => !(a == b);
}
