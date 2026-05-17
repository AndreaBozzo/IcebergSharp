namespace IcebergSharp.Catalog.Rest.Authentication;

public interface IRestCatalogAuthenticator
{
    ValueTask AuthenticateAsync(
        HttpRequestMessage request,
        RestCatalogAuthContext context,
        CancellationToken cancellationToken);
}
