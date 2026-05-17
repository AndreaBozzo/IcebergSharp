using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using IcebergSharp.Catalog.Rest.Authentication;
using IcebergSharp.Json;

namespace IcebergSharp.Catalog.Rest;

public sealed class RestCatalog : IAsyncDisposable, IDisposable
{
    private const string _listNamespacesEndpoint = "GET /v1/{prefix}/namespaces";
    private const string _loadNamespaceEndpoint = "GET /v1/{prefix}/namespaces/{namespace}";
    private const string _listTablesEndpoint = "GET /v1/{prefix}/namespaces/{namespace}/tables";
    private const string _loadTableEndpoint = "GET /v1/{prefix}/namespaces/{namespace}/tables/{table}";

    private readonly HttpClient _httpClient;
    private readonly RestCatalogOptions _options;
    private readonly bool _disposeHttpClient;
    private readonly SemaphoreSlim _configLock = new(1, 1);
    private RestCatalogConfig? _config;
    private bool _disposed;

    public RestCatalog(RestCatalogOptions options)
        : this(new HttpClient(), options, disposeHttpClient: true)
    {
    }

    public RestCatalog(HttpClient httpClient, RestCatalogOptions options)
        : this(httpClient, options, disposeHttpClient: false)
    {
    }

    private RestCatalog(HttpClient httpClient, RestCatalogOptions options, bool disposeHttpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _options.Validate();
        _disposeHttpClient = disposeHttpClient;
    }

    public async Task<RestCatalogConfig> LoadConfigAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (_config is not null)
        {
            return _config;
        }

        await _configLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_config is not null)
            {
                return _config;
            }

            Dictionary<string, string?>? query = string.IsNullOrWhiteSpace(_options.Warehouse)
                ? null
                : new Dictionary<string, string?> { ["warehouse"] = _options.Warehouse };
            HttpRequestMessage request = CreateRequest(HttpMethod.Get, "v1/config", query);
            CatalogConfigDto dto = await SendAsync(request, RestJsonContext.Default.CatalogConfigDto, cancellationToken).ConfigureAwait(false);
            _config = RestCatalogConfig.From(dto, _options.Properties);
            return _config;
        }
        finally
        {
            _configLock.Release();
        }
    }

    public async Task<IReadOnlyList<CatalogNamespace>> ListNamespacesAsync(
        CatalogNamespace? parent = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        RestCatalogConfig config = await EnsureConfigAsync(_listNamespacesEndpoint, cancellationToken).ConfigureAwait(false);
        Dictionary<string, string?> query = new(StringComparer.Ordinal);
        if (parent is not null)
        {
            query["parent"] = JoinNamespace(parent, config.NamespaceSeparator);
        }

        if (pageSize is > 0)
        {
            query["pageSize"] = pageSize.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        List<CatalogNamespace> result = [];
        string? pageToken = null;
        do
        {
            if (!string.IsNullOrEmpty(pageToken))
            {
                query["pageToken"] = pageToken;
            }

            HttpRequestMessage request = CreateRequest(HttpMethod.Get, BuildRoute("namespaces", config), query);
            ListNamespacesResponseDto response = await SendAsync(
                request,
                RestJsonContext.Default.ListNamespacesResponseDto,
                cancellationToken).ConfigureAwait(false);
            result.AddRange((response.Namespaces ?? []).Select(MapNamespace));
            pageToken = response.NextPageToken;
        }
        while (!string.IsNullOrEmpty(pageToken));

        return result;
    }

    public async Task<IReadOnlyDictionary<string, string>> LoadNamespacePropertiesAsync(
        CatalogNamespace @namespace,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(@namespace);
        RestCatalogConfig config = await EnsureConfigAsync(_loadNamespaceEndpoint, cancellationToken).ConfigureAwait(false);
        HttpRequestMessage request = CreateRequest(
            HttpMethod.Get,
            BuildRoute($"namespaces/{EncodeNamespacePath(@namespace, config)}", config),
            null);
        GetNamespaceResponseDto response = await SendAsync(
            request,
            RestJsonContext.Default.GetNamespaceResponseDto,
            cancellationToken).ConfigureAwait(false);
        return new Dictionary<string, string>(response.Properties ?? new Dictionary<string, string>(0, StringComparer.Ordinal), StringComparer.Ordinal);
    }

    public async Task<IReadOnlyList<TableIdentifier>> ListTablesAsync(
        CatalogNamespace @namespace,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(@namespace);
        RestCatalogConfig config = await EnsureConfigAsync(_listTablesEndpoint, cancellationToken).ConfigureAwait(false);
        Dictionary<string, string?> query = new(StringComparer.Ordinal);
        if (pageSize is > 0)
        {
            query["pageSize"] = pageSize.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        List<TableIdentifier> result = [];
        string? pageToken = null;
        do
        {
            if (!string.IsNullOrEmpty(pageToken))
            {
                query["pageToken"] = pageToken;
            }

            HttpRequestMessage request = CreateRequest(
                HttpMethod.Get,
                BuildRoute($"namespaces/{EncodeNamespacePath(@namespace, config)}/tables", config),
                query);
            ListTablesResponseDto response = await SendAsync(
                request,
                RestJsonContext.Default.ListTablesResponseDto,
                cancellationToken).ConfigureAwait(false);
            result.AddRange((response.Identifiers ?? []).Select(MapTableIdentifier));
            pageToken = response.NextPageToken;
        }
        while (!string.IsNullOrEmpty(pageToken));

        return result;
    }

    public async Task<RestTable> LoadTableAsync(
        TableIdentifier identifier,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        RestCatalogConfig config = await EnsureConfigAsync(_loadTableEndpoint, cancellationToken).ConfigureAwait(false);
        HttpRequestMessage request = CreateRequest(
            HttpMethod.Get,
            BuildRoute($"namespaces/{EncodeNamespacePath(identifier.Namespace, config)}/tables/{EscapeSegment(identifier.Name)}", config),
            new Dictionary<string, string?> { ["snapshots"] = "all" });
        LoadTableResponseDto response = await SendAsync(
            request,
            RestJsonContext.Default.LoadTableResponseDto,
            cancellationToken).ConfigureAwait(false);
        if (response.Metadata.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            throw new JsonException("load table response is missing metadata");
        }

        TableMetadata metadata = TableMetadataJson.Parse(response.Metadata.GetRawText());
        return new RestTable(identifier, metadata, response.MetadataLocation, response.Config);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _configLock.Dispose();
        if (_disposeHttpClient)
        {
            _httpClient.Dispose();
        }

        await ValueTask.CompletedTask;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _configLock.Dispose();
        if (_disposeHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    private async Task<RestCatalogConfig> EnsureConfigAsync(string endpoint, CancellationToken cancellationToken)
    {
        RestCatalogConfig config = await LoadConfigAsync(cancellationToken).ConfigureAwait(false);
        if (!config.Supports(endpoint))
        {
            throw new NotSupportedException($"REST catalog does not advertise support for endpoint '{endpoint}'.");
        }

        return config;
    }

    private async Task<T> SendAsync<T>(
        HttpRequestMessage request,
        System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo,
        CancellationToken cancellationToken)
    {
        RestCatalogConfig? config = _config;
        IReadOnlyDictionary<string, string> authConfig = config?.Properties ?? _options.Properties;
        var authContext = new RestCatalogAuthContext(_httpClient, _options.Uri, authConfig);
        await _options.Authentication.AuthenticateAsync(request, authContext, cancellationToken).ConfigureAwait(false);

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            await ThrowRestExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        }

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await JsonSerializer.DeserializeAsync(stream, typeInfo, cancellationToken).ConfigureAwait(false)
            ?? throw new JsonException("REST catalog returned an empty response");
    }

    private static async Task ThrowRestExceptionAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            IcebergErrorResponseDto? error = JsonSerializer.Deserialize(body, RestJsonContext.Default.IcebergErrorResponseDto);
            if (error?.Error is not null)
            {
                throw new RestCatalogException(
                    response.StatusCode,
                    error.Error.Message ?? $"REST catalog request failed with HTTP {(int)response.StatusCode}",
                    error.Error.Type,
                    body);
            }
        }
        catch (JsonException)
        {
            // Fall through to the generic exception below.
        }

        throw new RestCatalogException(
            response.StatusCode,
            $"REST catalog request failed with HTTP {(int)response.StatusCode}",
            responseBody: body);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string route, IReadOnlyDictionary<string, string?>? query)
    {
        Uri uri = BuildUri(route, query);
        return new HttpRequestMessage(method, uri);
    }

    private Uri BuildUri(string route, IReadOnlyDictionary<string, string?>? query)
    {
        var baseUri = _options.Uri.AbsoluteUri.TrimEnd('/');
        StringBuilder builder = new StringBuilder(baseUri).Append('/').Append(route.TrimStart('/'));
        if (query is { Count: > 0 })
        {
            var first = true;
            foreach ((var key, var value) in query)
            {
                if (string.IsNullOrEmpty(value))
                {
                    continue;
                }

                builder.Append(first ? '?' : '&');
                first = false;
                builder.Append(Uri.EscapeDataString(key)).Append('=').Append(Uri.EscapeDataString(value));
            }
        }

        return new Uri(builder.ToString(), UriKind.Absolute);
    }

    private string BuildRoute(string suffix, RestCatalogConfig config)
    {
        var prefix = _options.Prefix ?? config.Prefix;
        return string.IsNullOrWhiteSpace(prefix)
            ? $"v1/{suffix}"
            : $"v1/{EscapePrefix(prefix)}/{suffix}";
    }

    private static string EncodeNamespacePath(CatalogNamespace @namespace, RestCatalogConfig config)
        => JoinNamespace(@namespace, config.NamespaceSeparatorEncoded, escapeParts: true);

    private static string JoinNamespace(CatalogNamespace @namespace, string separator, bool escapeParts = false)
        => string.Join(separator, escapeParts ? @namespace.Parts.Select(EscapeSegment) : @namespace.Parts);

    private static string EscapePrefix(string prefix)
        => string.Join('/', prefix.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(EscapeSegment));

    private static string EscapeSegment(string value) => Uri.EscapeDataString(value);

    private static CatalogNamespace MapNamespace(NamespaceDto dto)
        => new(dto.Namespace ?? throw new JsonException("namespace response entry is missing namespace"));

    private static TableIdentifier MapTableIdentifier(TableIdentifierDto dto)
        => new(
            MapNamespace(dto.Namespace ?? throw new JsonException("table identifier is missing namespace")),
            string.IsNullOrEmpty(dto.Name) ? throw new JsonException("table identifier is missing name") : dto.Name);

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
