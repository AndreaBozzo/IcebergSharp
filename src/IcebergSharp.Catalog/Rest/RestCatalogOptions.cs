using IcebergSharp.Catalog.Rest.Authentication;

namespace IcebergSharp.Catalog.Rest;

public sealed class RestCatalogOptions
{
    public Uri Uri { get; init; } = null!;

    public string? Warehouse { get; init; }

    public string? Prefix { get; init; }

    public IReadOnlyDictionary<string, string> Properties { get; init; } =
        new Dictionary<string, string>(0, StringComparer.Ordinal);

    public IRestCatalogAuthenticator Authentication { get; init; } = AnonymousRestCatalogAuthentication.Instance;

    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(Uri);
        if (!Uri.IsAbsoluteUri)
        {
            throw new ArgumentException("REST catalog URI must be absolute", nameof(Uri));
        }

        if (!string.IsNullOrEmpty(Uri.Query))
        {
            throw new ArgumentException("REST catalog URI must not include a query string", nameof(Uri));
        }

        ArgumentNullException.ThrowIfNull(Authentication);
        ArgumentNullException.ThrowIfNull(Properties);
    }
}
