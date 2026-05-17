using System.Collections.ObjectModel;

namespace IcebergSharp.Catalog;

public sealed class CatalogNamespace : IEquatable<CatalogNamespace>
{
    public CatalogNamespace(IEnumerable<string> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        string[] copy = [.. parts.Select(RequirePart)];
        if (copy.Length == 0)
        {
            throw new ArgumentException("a namespace must contain at least one part", nameof(parts));
        }

        Parts = new ReadOnlyCollection<string>(copy);
    }

    public IReadOnlyList<string> Parts { get; }

    public static CatalogNamespace From(params string[] parts) => new(parts);

    public override string ToString() => string.Join('.', Parts);

    public bool Equals(CatalogNamespace? other)
        => other is not null && Parts.SequenceEqual(other.Parts, StringComparer.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as CatalogNamespace);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var part in Parts)
        {
            hash.Add(part, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    private static string RequirePart(string part)
        => string.IsNullOrWhiteSpace(part)
            ? throw new ArgumentException("namespace parts must not be empty or whitespace")
            : part;
}
