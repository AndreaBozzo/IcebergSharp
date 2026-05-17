using System.Net;
using IcebergSharp.Catalog;
using IcebergSharp.Catalog.Rest;
using IcebergSharp.Catalog.Rest.Authentication;
using IcebergSharp.Tests.Fixtures;
using Shouldly;
using Xunit;

namespace IcebergSharp.Tests.Catalog;

public sealed class RestCatalogTests
{
    [Fact]
    public async Task LoadTableDiscoversConfigAndParsesMetadata()
    {
        var metadataJson = FixtureLoader.Load("metadata/v2-minimal.json");
        using var handler = new QueueingHandler(
            request =>
            {
                request.Method.ShouldBe(HttpMethod.Get);
                request.RequestUri.ShouldNotBeNull().ToString().ShouldBe("https://catalog.example.test/api/v1/config?warehouse=analytics");
                return Json("""
                    {
                      "defaults": { "clients": "4" },
                      "overrides": { "prefix": "prod", "namespace-separator": "%1F" },
                      "endpoints": [ "GET /v1/{prefix}/namespaces/{namespace}/tables/{table}" ]
                    }
                    """);
            },
            request =>
            {
                request.Method.ShouldBe(HttpMethod.Get);
                request.RequestUri.ShouldNotBeNull().ToString().ShouldBe(
                    "https://catalog.example.test/api/v1/prod/namespaces/sales%1Fcurated/tables/orders?snapshots=all");
                return Json($$"""
                    {
                      "metadata-location": "s3://warehouse/sales/curated/orders/metadata/v1.metadata.json",
                      "config": { "io-impl": "custom" },
                      "metadata": {{metadataJson}}
                    }
                    """);
            });
        using var client = new HttpClient(handler);
        var catalog = new RestCatalog(client, new RestCatalogOptions
        {
            Uri = new Uri("https://catalog.example.test/api"),
            Warehouse = "analytics",
        });

        RestTable table = await catalog.LoadTableAsync(
            TableIdentifier.From(CatalogNamespace.From("sales", "curated"), "orders"));

        table.Identifier.ToString().ShouldBe("sales.curated.orders");
        table.Metadata.FormatVersion.ShouldBe(2);
        table.MetadataLocation.ShouldBe("s3://warehouse/sales/curated/orders/metadata/v1.metadata.json");
        table.Config["io-impl"].ShouldBe("custom");
        handler.PendingCount.ShouldBe(0);
    }

    [Fact]
    public async Task ListNamespacesAndTablesFollowsPageTokens()
    {
        using var handler = new QueueingHandler(
            _ => Json("""
                {
                  "endpoints": [
                    "GET /v1/{prefix}/namespaces",
                    "GET /v1/{prefix}/namespaces/{namespace}/tables"
                  ]
                }
                """),
            request =>
            {
                request.RequestUri.ShouldNotBeNull().ToString().ShouldBe(
                    "https://catalog.example.test/v1/namespaces?parent=sales&pageSize=1");
                return Json("""
                    {
                      "namespaces": [ { "namespace": [ "sales", "curated" ] } ],
                      "next-page-token": "next-ns"
                    }
                    """);
            },
            request =>
            {
                request.RequestUri.ShouldNotBeNull().ToString().ShouldBe(
                    "https://catalog.example.test/v1/namespaces?parent=sales&pageSize=1&pageToken=next-ns");
                return Json("""
                    { "namespaces": [ { "namespace": [ "sales", "raw" ] } ] }
                    """);
            },
            request =>
            {
                request.RequestUri.ShouldNotBeNull().ToString().ShouldBe(
                    "https://catalog.example.test/v1/namespaces/sales%1Fcurated/tables?pageSize=1");
                return Json("""
                    {
                      "identifiers": [
                        { "namespace": { "namespace": [ "sales", "curated" ] }, "name": "orders" }
                      ],
                      "next-page-token": "next-table"
                    }
                    """);
            },
            request =>
            {
                request.RequestUri.ShouldNotBeNull().ToString().ShouldBe(
                    "https://catalog.example.test/v1/namespaces/sales%1Fcurated/tables?pageSize=1&pageToken=next-table");
                return Json("""
                    {
                      "identifiers": [
                        { "namespace": { "namespace": [ "sales", "curated" ] }, "name": "customers" }
                      ]
                    }
                    """);
            });
        using var client = new HttpClient(handler);
        var catalog = new RestCatalog(client, new RestCatalogOptions { Uri = new Uri("https://catalog.example.test") });

        IReadOnlyList<CatalogNamespace> namespaces = await catalog.ListNamespacesAsync(CatalogNamespace.From("sales"), pageSize: 1);
        IReadOnlyList<TableIdentifier> tables = await catalog.ListTablesAsync(CatalogNamespace.From("sales", "curated"), pageSize: 1);

        namespaces.Select(ns => ns.ToString()).ShouldBe(["sales.curated", "sales.raw"]);
        tables.Select(t => t.ToString()).ShouldBe(["sales.curated.orders", "sales.curated.customers"]);
        handler.PendingCount.ShouldBe(0);
    }

    [Fact]
    public async Task BearerAuthenticationAddsAuthorizationHeader()
    {
        using var handler = new QueueingHandler(request =>
        {
            request.Headers.Authorization.ShouldNotBeNull().Scheme.ShouldBe("Bearer");
            request.Headers.Authorization.ShouldNotBeNull().Parameter.ShouldBe("static-token");
            return Json("""{ "endpoints": [ "GET /v1/{prefix}/namespaces" ] }""");
        });
        using var client = new HttpClient(handler);
        var catalog = new RestCatalog(client, new RestCatalogOptions
        {
            Uri = new Uri("https://catalog.example.test"),
            Authentication = new BearerTokenAuthentication("static-token"),
        });

        await catalog.LoadConfigAsync();

        handler.PendingCount.ShouldBe(0);
    }

    [Fact]
    public async Task OAuth2AuthenticationRequestsTokenAndReusesIt()
    {
        using var handler = new QueueingHandler(
            request =>
            {
                request.Method.ShouldBe(HttpMethod.Post);
                request.RequestUri.ShouldNotBeNull().ToString().ShouldBe("https://auth.example.test/token");
                var form = request.Content.ShouldNotBeNull().ReadAsStringAsync().GetAwaiter().GetResult();
                form.ShouldContain("grant_type=client_credentials");
                form.ShouldContain("client_id=client");
                form.ShouldContain("client_secret=secret");
                form.ShouldContain("scope=catalog");
                return Json("""{ "access_token": "oauth-token", "token_type": "bearer", "expires_in": 3600 }""");
            },
            request =>
            {
                request.Headers.Authorization.ShouldNotBeNull().Scheme.ShouldBe("Bearer");
                request.Headers.Authorization.ShouldNotBeNull().Parameter.ShouldBe("oauth-token");
                return Json("""{ "endpoints": [ "GET /v1/{prefix}/namespaces" ] }""");
            },
            request =>
            {
                request.Headers.Authorization.ShouldNotBeNull().Parameter.ShouldBe("oauth-token");
                request.RequestUri.ShouldNotBeNull().ToString().ShouldBe("https://catalog.example.test/v1/namespaces");
                return Json("""{ "namespaces": [ { "namespace": [ "sales" ] } ] }""");
            });
        using var client = new HttpClient(handler);
        var catalog = new RestCatalog(client, new RestCatalogOptions
        {
            Uri = new Uri("https://catalog.example.test"),
            Authentication = new OAuth2ClientCredentialsAuthentication(
                "client",
                "secret",
                scope: "catalog",
                tokenEndpoint: new Uri("https://auth.example.test/token")),
        });

        IReadOnlyList<CatalogNamespace> namespaces = await catalog.ListNamespacesAsync();

        namespaces.Single().ToString().ShouldBe("sales");
        handler.PendingCount.ShouldBe(0);
    }

    [Fact]
    public async Task AwsSigV4AuthenticationSignsCatalogRequests()
    {
        using var handler = new QueueingHandler(request =>
        {
            request.Headers.Authorization.ShouldNotBeNull().Scheme.ShouldBe("AWS4-HMAC-SHA256");
            var parameter = request.Headers.Authorization.ShouldNotBeNull().Parameter.ShouldNotBeNull();
            parameter.ShouldContain("Credential=AKIA_TEST/20260102/us-east-1/execute-api/aws4_request");
            parameter.ShouldContain("SignedHeaders=host;x-amz-content-sha256;x-amz-date;x-amz-security-token");
            request.Headers.GetValues("x-amz-date").Single().ShouldBe("20260102T030405Z");
            request.Headers.GetValues("x-amz-security-token").Single().ShouldBe("session");
            return Json("""{ "endpoints": [ "GET /v1/{prefix}/namespaces" ] }""");
        });
        using var client = new HttpClient(handler);
        var catalog = new RestCatalog(client, new RestCatalogOptions
        {
            Uri = new Uri("https://catalog.example.test"),
            Authentication = new AwsSigV4Authentication(
                "AKIA_TEST",
                "secret",
                "us-east-1",
                sessionToken: "session",
                timeProvider: new FixedTimeProvider(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero))),
        });

        await catalog.LoadConfigAsync();

        handler.PendingCount.ShouldBe(0);
    }

    [Fact]
    public async Task UnsupportedAdvertisedEndpointFailsBeforeRequest()
    {
        using var handler = new QueueingHandler(_ => Json("""{ "endpoints": [ "GET /v1/{prefix}/namespaces" ] }"""));
        using var client = new HttpClient(handler);
        var catalog = new RestCatalog(client, new RestCatalogOptions { Uri = new Uri("https://catalog.example.test") });

        NotSupportedException ex = await Should.ThrowAsync<NotSupportedException>(
            catalog.LoadTableAsync(TableIdentifier.From(CatalogNamespace.From("sales"), "orders")));

        ex.Message.ShouldContain("GET /v1/{prefix}/namespaces/{namespace}/tables/{table}");
        handler.PendingCount.ShouldBe(0);
    }

    [Fact]
    public async Task ErrorResponsesBecomeRestCatalogException()
    {
        using var handler = new QueueingHandler(_ => Error(HttpStatusCode.NotFound, """
            {
              "error": {
                "message": "No such namespace: sales",
                "type": "NoSuchNamespaceException",
                "code": 404
              }
            }
            """));
        using var client = new HttpClient(handler);
        var catalog = new RestCatalog(client, new RestCatalogOptions { Uri = new Uri("https://catalog.example.test") });

        RestCatalogException ex = await Should.ThrowAsync<RestCatalogException>(catalog.LoadConfigAsync());

        ex.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        ex.ErrorType.ShouldBe("NoSuchNamespaceException");
        ex.Message.ShouldBe("No such namespace: sales");
    }

    private static HttpResponseMessage Json(string json)
        => new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        };

    private static HttpResponseMessage Error(HttpStatusCode statusCode, string json)
        => new(statusCode)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        };

    private sealed class QueueingHandler(params Func<HttpRequestMessage, Task<HttpResponseMessage>>[] handlers) : HttpMessageHandler, IDisposable
    {
        private readonly Queue<Func<HttpRequestMessage, Task<HttpResponseMessage>>> _handlers = new(handlers);

        public QueueingHandler(params Func<HttpRequestMessage, HttpResponseMessage>[] handlers)
            : this([.. handlers.Select<Func<HttpRequestMessage, HttpResponseMessage>, Func<HttpRequestMessage, Task<HttpResponseMessage>>>(
                handler => request => Task.FromResult(handler(request)))])
        {
        }

        public int PendingCount => _handlers.Count;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _handlers.Count.ShouldBeGreaterThan(0, $"unexpected request: {request.Method} {request.RequestUri}");
            return _handlers.Dequeue()(request);
        }

        protected override void Dispose(bool disposing)
        {
            _handlers.Clear();
            base.Dispose(disposing);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
