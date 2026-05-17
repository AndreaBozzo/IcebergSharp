using System.Text.Json;
using System.Text.Json.Serialization;

namespace IcebergSharp.Catalog.Rest;

internal sealed class CatalogConfigDto
{
    [JsonPropertyName("defaults")] public Dictionary<string, string>? Defaults { get; set; }
    [JsonPropertyName("overrides")] public Dictionary<string, string>? Overrides { get; set; }
    [JsonPropertyName("endpoints")] public List<string>? Endpoints { get; set; }
}

internal sealed class LoadTableResponseDto
{
    [JsonPropertyName("metadata-location")] public string? MetadataLocation { get; set; }
    [JsonPropertyName("metadata")] public JsonElement Metadata { get; set; }
    [JsonPropertyName("config")] public Dictionary<string, string>? Config { get; set; }
}

internal sealed class ListNamespacesResponseDto
{
    [JsonPropertyName("namespaces")] public List<NamespaceDto>? Namespaces { get; set; }
    [JsonPropertyName("next-page-token")] public string? NextPageToken { get; set; }
}

internal sealed class GetNamespaceResponseDto
{
    [JsonPropertyName("namespace")] public NamespaceDto? Namespace { get; set; }
    [JsonPropertyName("properties")] public Dictionary<string, string>? Properties { get; set; }
}

internal sealed class ListTablesResponseDto
{
    [JsonPropertyName("identifiers")] public List<TableIdentifierDto>? Identifiers { get; set; }
    [JsonPropertyName("next-page-token")] public string? NextPageToken { get; set; }
}

internal sealed class NamespaceDto
{
    [JsonPropertyName("namespace")] public List<string>? Namespace { get; set; }
}

internal sealed class TableIdentifierDto
{
    [JsonPropertyName("namespace")] public NamespaceDto? Namespace { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
}

internal sealed class IcebergErrorResponseDto
{
    [JsonPropertyName("error")] public IcebergErrorDto? Error { get; set; }
}

internal sealed class IcebergErrorDto
{
    [JsonPropertyName("message")] public string? Message { get; set; }
    [JsonPropertyName("type")] public string? Type { get; set; }
    [JsonPropertyName("code")] public int? Code { get; set; }
}

internal sealed class OAuthTokenResponseDto
{
    [JsonPropertyName("access_token")] public string? AccessToken { get; set; }
    [JsonPropertyName("token_type")] public string? TokenType { get; set; }
    [JsonPropertyName("expires_in")] public int? ExpiresIn { get; set; }
}
