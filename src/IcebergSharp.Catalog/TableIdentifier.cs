namespace IcebergSharp.Catalog;

public sealed class TableIdentifier(CatalogNamespace @namespace, string name) : IEquatable<TableIdentifier>
{
    public CatalogNamespace Namespace { get; } = @namespace ?? throw new ArgumentNullException(nameof(@namespace));

    public string Name { get; } = string.IsNullOrWhiteSpace(name)
            ? throw new ArgumentException("table name must not be empty or whitespace", nameof(name))
            : name;

    public static TableIdentifier From(CatalogNamespace @namespace, string name) => new(@namespace, name);

    public static TableIdentifier From(IEnumerable<string> namespaceParts, string name) => new(new CatalogNamespace(namespaceParts), name);

    public override string ToString() => $"{Namespace}.{Name}";

    public bool Equals(TableIdentifier? other)
        => other is not null && Namespace.Equals(other.Namespace) && string.Equals(Name, other.Name, StringComparison.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as TableIdentifier);

    public override int GetHashCode() => HashCode.Combine(Namespace, StringComparer.Ordinal.GetHashCode(Name));
}
