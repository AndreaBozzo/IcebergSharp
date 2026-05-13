namespace IcebergSharp.Types;

/// <summary>
/// Iceberg list type. The element is modelled as a <see cref="NestedField"/> so it
/// can carry a stable element-id and required/optional flag, mirroring the
/// spec's <c>element-id</c> / <c>element-required</c> fields.
/// </summary>
public sealed class ListType : IcebergType
{
    public NestedField Element { get; }

    public ListType(NestedField element)
    {
        ArgumentNullException.ThrowIfNull(element);
        Element = element;
    }

    public int ElementId => Element.Id;
    public IcebergType ElementType => Element.Type;
    public bool ElementRequired => Element.Required;

    public override TypeId TypeId => TypeId.List;
    public override bool IsPrimitive => false;
    public override T Accept<T>(ITypeVisitor<T> visitor) => visitor.VisitList(this);

    public override string ToString() => $"list<{Element.Type}>";

    public override bool Equals(IcebergType? other)
        => other is ListType l && l.Element.Equals(Element);

    public override int GetHashCode() => HashCode.Combine(TypeId.List, Element);
}
