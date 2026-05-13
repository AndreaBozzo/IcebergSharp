namespace IcebergSharp;

public enum SortDirection
{
    Ascending,
    Descending,
}

public enum NullOrder
{
    NullsFirst,
    NullsLast,
}

public sealed class SortField : IEquatable<SortField>
{
    public PartitionTransform Transform { get; }
    public int SourceId { get; }
    public SortDirection Direction { get; }
    public NullOrder NullOrder { get; }

    public SortField(PartitionTransform transform, int sourceId, SortDirection direction, NullOrder nullOrder)
    {
        ArgumentNullException.ThrowIfNull(transform);
        Transform = transform;
        SourceId = sourceId;
        Direction = direction;
        NullOrder = nullOrder;
    }

    public bool Equals(SortField? other)
        => other is not null
        && Transform.Equals(other.Transform)
        && SourceId == other.SourceId
        && Direction == other.Direction
        && NullOrder == other.NullOrder;

    public override bool Equals(object? obj) => Equals(obj as SortField);
    public override int GetHashCode() => HashCode.Combine(Transform, SourceId, Direction, NullOrder);
}

public sealed class SortOrder : IEquatable<SortOrder>
{
    public int OrderId { get; }
    public IReadOnlyList<SortField> Fields { get; }

    public SortOrder(int orderId, IEnumerable<SortField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        OrderId = orderId;
        Fields = [.. fields];
    }

    public bool IsUnsorted => Fields.Count == 0;

    public bool Equals(SortOrder? other)
        => other is not null && OrderId == other.OrderId && Fields.SequenceEqual(other.Fields);

    public override bool Equals(object? obj) => Equals(obj as SortOrder);

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(OrderId);
        foreach (SortField f in Fields)
        {
            hc.Add(f);
        }

        return hc.ToHashCode();
    }
}
