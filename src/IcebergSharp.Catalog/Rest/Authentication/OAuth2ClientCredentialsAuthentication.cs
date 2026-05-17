using System.Net.Http.Headers;
using System.Text.Json;

namespace IcebergSharp.Catalog.Rest.Authentication;

public sealed class OAuth2ClientCredentialsAuthentication(
    string clientId,
    string clientSecret,
    string? scope = null,
    Uri? tokenEndpoint = null) : IRestCatalogAuthenticator, IDisposable
{
    private readonly string _clientId = string.IsNullOrWhiteSpace(clientId)
            ? throw new ArgumentException("OAuth2 client id must not be empty or whitespace", nameof(clientId))
            : clientId;
    private readonly string _clientSecret = string.IsNullOrWhiteSpace(clientSecret)
            ? throw new ArgumentException("OAuth2 client secret must not be empty or whitespace", nameof(clientSecret))
            : clientSecret;
    private readonly string? _scope = scope;
    private readonly Uri? _tokenEndpoint = tokenEndpoint;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private string? _accessToken;
    private DateTimeOffset _expiresAt = DateTimeOffset.MinValue;

    public async ValueTask AuthenticateAsync(
        HttpRequestMessage request,
        RestCatalogAuthContext context,
        CancellationToken cancellationToken)
    {
        var token = await GetTokenAsync(context, cancellationToken).ConfigureAwait(false);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public void Dispose() => _refreshLock.Dispose();

    private async ValueTask<string> GetTokenAsync(RestCatalogAuthContext context, CancellationToken cancellationToken)
    {
        if (_accessToken is { Length: > 0 } && DateTimeOffset.UtcNow < _expiresAt)
        {
            return _accessToken;
        }

        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_accessToken is { Length: > 0 } && DateTimeOffset.UtcNow < _expiresAt)
            {
                return _accessToken;
            }

            Uri endpoint = ResolveTokenEndpoint(context);
            Dictionary<string, string> fields = new(StringComparer.Ordinal)
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = _clientId,
                ["client_secret"] = _clientSecret,
            };
            if (!string.IsNullOrWhiteSpace(_scope))
            {
                fields["scope"] = _scope;
            }

            using var content = new FormUrlEncodedContent(fields);
            using HttpResponseMessage response = await context.HttpClient.PostAsync(endpoint, content, cancellationToken).ConfigureAwait(false);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new RestCatalogException(response.StatusCode, "OAuth2 token request failed", responseBody: responseBody);
            }

            OAuthTokenResponseDto token = JsonSerializer.Deserialize(responseBody, RestJsonContext.Default.OAuthTokenResponseDto)
                ?? throw new JsonException("OAuth2 token endpoint returned an empty response");
            if (string.IsNullOrWhiteSpace(token.AccessToken))
            {
                throw new JsonException("OAuth2 token endpoint did not return access_token");
            }

            _accessToken = token.AccessToken;
            var lifetime = token.ExpiresIn is > 120 ? token.ExpiresIn.Value - 60 : token.ExpiresIn ?? 300;
            _expiresAt = DateTimeOffset.UtcNow.AddSeconds(lifetime);
            return _accessToken;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private Uri ResolveTokenEndpoint(RestCatalogAuthContext context)
    {
        if (_tokenEndpoint is not null)
        {
            return _tokenEndpoint;
        }

        if (context.Configuration.TryGetValue("oauth2-server-uri", out var configured)
            && Uri.TryCreate(configured, UriKind.Absolute, out Uri? configuredUri))
        {
            return configuredUri;
        }

        var baseUri = context.CatalogUri.AbsoluteUri.TrimEnd('/');
        return new Uri($"{baseUri}/v1/oauth/tokens", UriKind.Absolute);
    }
}
