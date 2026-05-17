using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace IcebergSharp.Catalog.Rest.Authentication;

public sealed class AwsSigV4Authentication(
    string accessKeyId,
    string secretAccessKey,
    string region,
    string service = "execute-api",
    string? sessionToken = null,
    TimeProvider? timeProvider = null) : IRestCatalogAuthenticator
{
    private const string _algorithm = "AWS4-HMAC-SHA256";
    private readonly string _accessKeyId = Require(accessKeyId, nameof(accessKeyId));
    private readonly string _secretAccessKey = Require(secretAccessKey, nameof(secretAccessKey));
    private readonly string _region = Require(region, nameof(region));
    private readonly string _service = Require(service, nameof(service));
    private readonly string? _sessionToken = sessionToken;
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async ValueTask AuthenticateAsync(
        HttpRequestMessage request,
        RestCatalogAuthContext context,
        CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        var amzDate = now.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var dateStamp = now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var payloadHash = await HashPayloadAsync(request, cancellationToken).ConfigureAwait(false);

        request.Headers.Host = request.RequestUri?.Authority;
        request.Headers.Remove("x-amz-date");
        request.Headers.TryAddWithoutValidation("x-amz-date", amzDate);
        request.Headers.Remove("x-amz-content-sha256");
        request.Headers.TryAddWithoutValidation("x-amz-content-sha256", payloadHash);

        if (!string.IsNullOrWhiteSpace(_sessionToken))
        {
            request.Headers.Remove("x-amz-security-token");
            request.Headers.TryAddWithoutValidation("x-amz-security-token", _sessionToken);
        }

        string[] signedHeaderNames = string.IsNullOrWhiteSpace(_sessionToken)
            ? ["host", "x-amz-content-sha256", "x-amz-date"]
            : ["host", "x-amz-content-sha256", "x-amz-date", "x-amz-security-token"];
        var signedHeaders = string.Join(';', signedHeaderNames);
        var canonicalRequest = BuildCanonicalRequest(request, signedHeaderNames, payloadHash);
        var credentialScope = $"{dateStamp}/{_region}/{_service}/aws4_request";
        var stringToSign = string.Join('\n',
            _algorithm,
            amzDate,
            credentialScope,
            ToHex(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalRequest))));

        var signingKey = BuildSigningKey(dateStamp);
        var signature = ToHex(Hmac(signingKey, stringToSign));
        request.Headers.Authorization = new AuthenticationHeaderValue(
            _algorithm,
            $"Credential={_accessKeyId}/{credentialScope}, SignedHeaders={signedHeaders}, Signature={signature}");
    }

    private static async ValueTask<string> HashPayloadAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Content is null)
        {
            return ToHex(SHA256.HashData([]));
        }

        var body = await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        var replacement = new ByteArrayContent(body);
        foreach ((var key, IEnumerable<string> values) in request.Content.Headers)
        {
            replacement.Headers.TryAddWithoutValidation(key, values);
        }

        request.Content = replacement;
        return ToHex(SHA256.HashData(body));
    }

    private static string BuildCanonicalRequest(
        HttpRequestMessage request,
        IReadOnlyCollection<string> signedHeaderNames,
        string payloadHash)
    {
        Uri uri = request.RequestUri ?? throw new InvalidOperationException("request URI is required for SigV4 signing");
        var canonicalHeaders = new StringBuilder();
        foreach (var headerName in signedHeaderNames)
        {
            var value = headerName == "host"
                ? uri.Authority
                : string.Join(',', request.Headers.GetValues(headerName).Select(NormalizeHeaderValue));
            canonicalHeaders.Append(headerName).Append(':').Append(value).Append('\n');
        }

        return string.Join('\n',
            request.Method.Method,
            string.IsNullOrEmpty(uri.AbsolutePath) ? "/" : uri.AbsolutePath,
            CanonicalQueryString(uri),
            canonicalHeaders.ToString(),
            string.Join(';', signedHeaderNames),
            payloadHash);
    }

    private static string CanonicalQueryString(Uri uri)
    {
        var query = uri.Query;
        if (query.Length <= 1)
        {
            return string.Empty;
        }

        return string.Join('&',
            query[1..]
                .Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Select(static part =>
                {
                    var separator = part.IndexOf('=', StringComparison.Ordinal);
                    return separator < 0
                        ? (Name: part, Value: string.Empty)
                        : (Name: part[..separator], Value: part[(separator + 1)..]);
                })
                .OrderBy(p => p.Name, StringComparer.Ordinal)
                .ThenBy(p => p.Value, StringComparer.Ordinal)
                .Select(p => $"{p.Name}={p.Value}"));
    }

    private byte[] BuildSigningKey(string dateStamp)
    {
        var dateKey = Hmac(Encoding.UTF8.GetBytes("AWS4" + _secretAccessKey), dateStamp);
        var regionKey = Hmac(dateKey, _region);
        var serviceKey = Hmac(regionKey, _service);
        return Hmac(serviceKey, "aws4_request");
    }

    private static byte[] Hmac(byte[] key, string value)
    {
        using var hmac = new HMACSHA256(key);
        return hmac.ComputeHash(Encoding.UTF8.GetBytes(value));
    }

    private static string NormalizeHeaderValue(string value) => string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string ToHex(byte[] bytes) => Convert.ToHexString(bytes).ToLowerInvariant();

    private static string Require(string value, string name)
        => string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"{name} must not be empty or whitespace", name)
            : value;
}
