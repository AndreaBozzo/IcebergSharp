namespace IcebergSharp.Catalog.Rest.Authentication;

public sealed class AnonymousRestCatalogAuthentication : IRestCatalogAuthenticator
{
    public static AnonymousRestCatalogAuthentication Instance { get; } = new();

    private AnonymousRestCatalogAuthentication()
    {
    }

    public ValueTask AuthenticateAsync(
        HttpRequestMessage request,
        RestCatalogAuthContext context,
        CancellationToken cancellationToken)
        => ValueTask.CompletedTask;
}
