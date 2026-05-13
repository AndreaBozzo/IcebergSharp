namespace IcebergSharp;

/// <summary>
/// Iceberg transform applied to a source column to produce a partition value.
/// Stored as the raw spec string so unknown transforms (e.g. <c>bucket[16]</c>,
/// <c>truncate[10]</c>) survive a round-trip.
/// </summary>
public sealed class PartitionTransform : IEquatable<PartitionTransform>
{
    public string Spec { get; }

    public PartitionTransform(string spec)
    {
        ArgumentException.ThrowIfNullOrEmpty(spec);
        Spec = spec;
    }

    public static PartitionTransform Identity { get; } = new("identity");
    public static PartitionTransform Year { get; } = new("year");
    public static PartitionTransform Month { get; } = new("month");
    public static PartitionTransform Day { get; } = new("day");
    public static PartitionTransform Hour { get; } = new("hour");
    public static PartitionTransform Void { get; } = new("void");

    public static PartitionTransform Bucket(int n) => new($"bucket[{n}]");

    public static PartitionTransform Truncate(int width) => new($"truncate[{width}]");

    public bool Equals(PartitionTransform? other)
        => other is not null && string.Equals(Spec, other.Spec, StringComparison.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as PartitionTransform);
    public override int GetHashCode() => Spec.GetHashCode(StringComparison.Ordinal);
    public override string ToString() => Spec;
}

public sealed class PartitionField : IEquatable<PartitionField>
{
    public int SourceId { get; }
    public int FieldId { get; }
    public string Name { get; }
    public PartitionTransform Transform { get; }

    public PartitionField(int sourceId, int fieldId, string name, PartitionTransform transform)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(transform);

        SourceId = sourceId;
        FieldId = fieldId;
        Name = name;
        Transform = transform;
    }

    public bool Equals(PartitionField? other)
        => other is not null
        && SourceId == other.SourceId
        && FieldId == other.FieldId
        && Name == other.Name
        && Transform.Equals(other.Transform);

    public override bool Equals(object? obj) => Equals(obj as PartitionField);
    public override int GetHashCode() => HashCode.Combine(SourceId, FieldId, Name, Transform);
    public override string ToString() => $"{FieldId}: {Name} = {Transform}({SourceId})";
}

public sealed class PartitionSpec : IEquatable<PartitionSpec>
{
    public int SpecId { get; }
    public IReadOnlyList<PartitionField> Fields { get; }

    public PartitionSpec(int specId, IEnumerable<PartitionField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        SpecId = specId;
        Fields = [.. fields];
    }

    public bool IsUnpartitioned => Fields.Count == 0;

    public bool Equals(PartitionSpec? other)
        => other is not null
        && SpecId == other.SpecId
        && Fields.SequenceEqual(other.Fields);

    public override bool Equals(object? obj) => Equals(obj as PartitionSpec);

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(SpecId);
        foreach (PartitionField f in Fields)
        {
            hc.Add(f);
        }

        return hc.ToHashCode();
    }
}
