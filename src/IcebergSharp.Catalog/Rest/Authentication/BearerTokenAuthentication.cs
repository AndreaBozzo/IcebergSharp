using System.Net.Http.Headers;

namespace IcebergSharp.Catalog.Rest.Authentication;

public sealed class BearerTokenAuthentication(string token) : IRestCatalogAuthenticator
{
    private readonly string _token = string.IsNullOrWhiteSpace(token)
        ? throw new ArgumentException("bearer token must not be empty or whitespace", nameof(token))
        : token;

    public ValueTask AuthenticateAsync(
        HttpRequestMessage request,
        RestCatalogAuthContext context,
        CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        return ValueTask.CompletedTask;
    }
}
