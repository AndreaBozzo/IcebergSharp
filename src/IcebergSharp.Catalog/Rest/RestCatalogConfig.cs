using System.Collections.ObjectModel;

namespace IcebergSharp.Catalog.Rest;

public sealed class RestCatalogConfig
{
    private static readonly string[] _defaultEndpoints =
    [
        "GET /v1/{prefix}/namespaces",
        "POST /v1/{prefix}/namespaces",
        "GET /v1/{prefix}/namespaces/{namespace}",
        "DELETE /v1/{prefix}/namespaces/{namespace}",
        "POST /v1/{prefix}/namespaces/{namespace}/properties",
        "GET /v1/{prefix}/namespaces/{namespace}/tables",
        "POST /v1/{prefix}/namespaces/{namespace}/tables",
        "GET /v1/{prefix}/namespaces/{namespace}/tables/{table}",
        "POST /v1/{prefix}/namespaces/{namespace}/tables/{table}",
        "DELETE /v1/{prefix}/namespaces/{namespace}/tables/{table}",
        "POST /v1/{prefix}/namespaces/{namespace}/register",
        "POST /v1/{prefix}/namespaces/{namespace}/tables/{table}/metrics",
        "POST /v1/{prefix}/tables/rename",
        "POST /v1/{prefix}/transactions/commit",
    ];

    public RestCatalogConfig(
        IReadOnlyDictionary<string, string>? defaults,
        IReadOnlyDictionary<string, string>? overrides,
        IReadOnlyDictionary<string, string>? properties,
        IReadOnlyCollection<string>? endpoints)
    {
        Defaults = ToReadOnlyDictionary(defaults);
        Overrides = ToReadOnlyDictionary(overrides);
        Properties = ToReadOnlyDictionary(properties);
        Endpoints = new ReadOnlyCollection<string>([.. (endpoints is { Count: > 0 } ? endpoints : _defaultEndpoints)]);
    }

    public IReadOnlyDictionary<string, string> Defaults { get; }

    public IReadOnlyDictionary<string, string> Overrides { get; }

    public IReadOnlyDictionary<string, string> Properties { get; }

    public IReadOnlyCollection<string> Endpoints { get; }

    public string NamespaceSeparator => Uri.UnescapeDataString(NamespaceSeparatorEncoded);

    internal string NamespaceSeparatorEncoded => Properties.TryGetValue("namespace-separator", out var separator) && separator.Length > 0
        ? separator
        : "%1F";

    public string? Prefix => Properties.TryGetValue("prefix", out var prefix) ? prefix : null;

    public bool Supports(string endpoint) => Endpoints.Contains(endpoint, StringComparer.Ordinal);

    internal static RestCatalogConfig From(CatalogConfigDto dto, IReadOnlyDictionary<string, string> clientProperties)
    {
        Dictionary<string, string> merged = new(StringComparer.Ordinal);
        Merge(merged, dto.Defaults);
        Merge(merged, clientProperties);
        Merge(merged, dto.Overrides);
        return new RestCatalogConfig(dto.Defaults, dto.Overrides, merged, dto.Endpoints);
    }

    private static void Merge(Dictionary<string, string> target, IReadOnlyDictionary<string, string>? source)
    {
        if (source is null)
        {
            return;
        }

        foreach ((var key, var value) in source)
        {
            target[key] = value;
        }
    }

    private static ReadOnlyDictionary<string, string> ToReadOnlyDictionary(IReadOnlyDictionary<string, string>? source)
        => new(source is null
            ? new Dictionary<string, string>(0, StringComparer.Ordinal)
            : new Dictionary<string, string>(source, StringComparer.Ordinal));
}
