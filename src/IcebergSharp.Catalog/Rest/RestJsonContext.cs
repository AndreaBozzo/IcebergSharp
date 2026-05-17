using System.Text.Json.Serialization;

namespace IcebergSharp.Catalog.Rest;

[JsonSourceGenerationOptions(
    GenerationMode = JsonSourceGenerationMode.Default,
    PropertyNameCaseInsensitive = false,
    WriteIndented = false,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(CatalogConfigDto))]
[JsonSerializable(typeof(LoadTableResponseDto))]
[JsonSerializable(typeof(ListNamespacesResponseDto))]
[JsonSerializable(typeof(GetNamespaceResponseDto))]
[JsonSerializable(typeof(ListTablesResponseDto))]
[JsonSerializable(typeof(NamespaceDto))]
[JsonSerializable(typeof(TableIdentifierDto))]
[JsonSerializable(typeof(IcebergErrorResponseDto))]
[JsonSerializable(typeof(IcebergErrorDto))]
[JsonSerializable(typeof(OAuthTokenResponseDto))]
internal sealed partial class RestJsonContext : JsonSerializerContext;
