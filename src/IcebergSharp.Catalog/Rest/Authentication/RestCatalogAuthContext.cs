namespace IcebergSharp.Catalog.Rest.Authentication;

public sealed class RestCatalogAuthContext
{
    internal RestCatalogAuthContext(
        HttpClient httpClient,
        Uri catalogUri,
        IReadOnlyDictionary<string, string> configuration)
    {
        HttpClient = httpClient;
        CatalogUri = catalogUri;
        Configuration = configuration;
    }

    public HttpClient HttpClient { get; }

    public Uri CatalogUri { get; }

    public IReadOnlyDictionary<string, string> Configuration { get; }
}
