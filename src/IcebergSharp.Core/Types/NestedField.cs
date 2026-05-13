namespace IcebergSharp.Types;

/// <summary>
/// A named field inside a struct (or the synthetic field that wraps a list element
/// or map key/value). Field ids are stable across schema evolution and are the
/// resolution key when reading column-id-based formats like Parquet.
/// </summary>
public sealed class NestedField : IEquatable<NestedField>
{
    public int Id { get; }
    public string Name { get; }
    public bool Required { get; }
    public IcebergType Type { get; }
    public string? Doc { get; }
    public string? InitialDefault { get; }
    public string? WriteDefault { get; }

    public NestedField(
        int id,
        string name,
        bool required,
        IcebergType type,
        string? doc = null,
        string? initialDefault = null,
        string? writeDefault = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(type);

        Id = id;
        Name = name;
        Required = required;
        Type = type;
        Doc = doc;
        InitialDefault = initialDefault;
        WriteDefault = writeDefault;
    }

    public bool IsOptional => !Required;

    public bool Equals(NestedField? other)
        => other is not null
        && Id == other.Id
        && Name == other.Name
        && Required == other.Required
        && Type.Equals(other.Type)
        && Doc == other.Doc
        && InitialDefault == other.InitialDefault
        && WriteDefault == other.WriteDefault;

    public override bool Equals(object? obj) => Equals(obj as NestedField);

    public override int GetHashCode() => HashCode.Combine(Id, Name, Required, Type, Doc);

    public override string ToString() => $"{Id}: {Name} ({(Required ? "required" : "optional")}) {Type}";
}
