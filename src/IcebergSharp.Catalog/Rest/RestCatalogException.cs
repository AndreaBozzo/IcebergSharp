using System.Net;

namespace IcebergSharp.Catalog.Rest;

public sealed class RestCatalogException(
    HttpStatusCode statusCode,
    string message,
    string? errorType = null,
    string? responseBody = null) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;

    public string? ErrorType { get; } = errorType;

    public string? ResponseBody { get; } = responseBody;
}
