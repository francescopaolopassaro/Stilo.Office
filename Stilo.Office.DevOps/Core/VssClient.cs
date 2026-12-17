using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Stilo.Office.DevOps;

/// <summary>
/// Client base di tutte le aree API (equivalente a Client del Python): scopre le risorse del server,
/// negozia la versione, invia la richiesta e converte gli errori nelle eccezioni della libreria.
/// </summary>
public abstract class VssClient
{
    public const string ContinuationTokenHeader = "X-MS-ContinuationToken";
    private const string SessionHeader = "X-TFS-Session";

    private static readonly HttpClient SharedHttp = new(new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
    });

    private static readonly ConcurrentDictionary<string, IReadOnlyList<ApiResourceLocation>> LocationsCache = new();
    private static readonly string SessionId = Guid.NewGuid().ToString();

    private readonly HttpClient _http;

    protected VssClient(string baseUrl, AzureDevOpsCredential? credentials = null, HttpClient? httpClient = null)
    {
        Config = new ClientConfiguration(baseUrl) { Credentials = credentials };
        NormalizedUrl = baseUrl.TrimEnd('/').ToLowerInvariant();
        _http = httpClient ?? SharedHttp;
    }

    public ClientConfiguration Config { get; }

    public string NormalizedUrl { get; }

    public void AddUserAgent(string? userAgent)
    {
        if (!string.IsNullOrWhiteSpace(userAgent))
        {
            Config.UserAgents.Add(userAgent);
        }
    }

    /// <summary>Contenuto JSON per il corpo della richiesta.</summary>
    protected static HttpContent? JsonBody(object? body, string mediaType = "application/json")
    {
        if (body is null)
        {
            return null;
        }

        var content = new StringContent(AzureDevOpsSerializer.Serialize(body), Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue(mediaType) { CharSet = "utf-8" };
        return content;
    }

    /// <summary>Contenuto binario (upload di file) per il corpo della richiesta.</summary>
    protected static HttpContent? StreamBody(Stream? stream, string mediaType = "application/octet-stream")
    {
        if (stream is null)
        {
            return null;
        }

        var content = new StreamContent(stream);
        content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        return content;
    }

    protected async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string locationId,
        string version,
        IReadOnlyDictionary<string, string>? routeValues = null,
        IReadOnlyDictionary<string, object?>? queryParameters = null,
        HttpContent? content = null,
        string mediaType = "application/json",
        string acceptMediaType = "application/json",
        IReadOnlyDictionary<string, string>? additionalHeaders = null,
        CancellationToken cancellationToken = default)
    {
        var (location, deploymentUrl) = await FindLocationAsync(locationId, cancellationToken).ConfigureAwait(false);

        var route = new Dictionary<string, string>(routeValues ?? new Dictionary<string, string>(), StringComparer.Ordinal)
        {
            ["area"] = location.Area ?? string.Empty,
            ["resource"] = location.ResourceName ?? string.Empty
        };

        var path = AzureDevOpsUrl.BuildRoute(location.RouteTemplate, route);
        var baseUrl = deploymentUrl ?? Config.BaseUrl;
        var url = baseUrl.TrimEnd('/') + "/" + path + AzureDevOpsUrl.BuildQuery(queryParameters);

        var negotiated = AzureDevOpsVersionNegotiator.Negotiate(location, version)
            ?? throw new AzureDevOpsException($"The API resource {locationId} is no longer supported by the server at {Config.BaseUrl}.");

        using var request = new HttpRequestMessage(method, url) { Content = content };
        request.Headers.TryAddWithoutValidation("Accept", acceptMediaType + ";api-version=" + negotiated);
        ApplyCommonHeaders(request);

        if (additionalHeaders is not null)
        {
            foreach (var header in additionalHeaders)
            {
                request.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        return await SendCoreAsync(request, cancellationToken).ConfigureAwait(false);
    }

    protected static async Task<T?> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using (response)
        {
            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return AzureDevOpsSerializer.Deserialize<T>(json);
        }
    }

    /// <summary>Legge una collezione avvolta in { count, value: [...] } (o un array nudo).</summary>
    protected static async Task<List<T>> ReadListAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using (response)
        {
            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return new List<T>(AzureDevOpsSerializer.DeserializeList<T>(json));
        }
    }

    /// <summary>Restituisce il flusso del corpo: chi chiama ne e' il proprietario e lo chiude.</summary>
    protected static async Task<Stream> ReadStreamAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var inner = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return new ResponseStream(inner, response);
    }

    protected static string? GetContinuationToken(HttpResponseMessage response)
    {
        return response.Headers.TryGetValues(ContinuationTokenHeader, out var values) ? values.FirstOrDefault() : null;
    }

    internal static void ClearLocationsCache() => LocationsCache.Clear();

    private void ApplyCommonHeaders(HttpRequestMessage request)
    {
        request.Headers.TryAddWithoutValidation("X-TFS-FedAuthRedirect", "Suppress");
        request.Headers.TryAddWithoutValidation("X-VSS-ForceMsaPassThrough", "true");
        request.Headers.TryAddWithoutValidation(SessionHeader, SessionId);
        request.Headers.TryAddWithoutValidation("User-Agent", string.Join(' ', Config.UserAgents));

        foreach (var header in Config.AdditionalHeaders)
        {
            request.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        Config.Credentials?.Apply(request);
    }

    private async Task<HttpResponseMessage> SendCoreAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new AzureDevOpsException($"The request to {request.RequestUri} failed: {ex.Message}", ex);
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            throw await BuildErrorAsync(request, response, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<Exception> BuildErrorAsync(HttpRequestMessage request, HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = response.Content is null ? null : await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var contentType = response.Content?.Headers.ContentType?.MediaType;
        var errorMessage = string.Empty;

        if (contentType is null || !contentType.Contains("text/plain", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var wrapped = AzureDevOpsSerializer.Deserialize<WrappedException>(body ?? string.Empty);
                if (wrapped?.Message is not null)
                {
                    return new AzureDevOpsServiceException(wrapped, response.StatusCode, body);
                }

                var improper = AzureDevOpsSerializer.DeserializeUnwrapped<ImproperException>(body ?? string.Empty);
                if (improper?.Message is not null)
                {
                    return new AzureDevOpsRequestException(improper.Message, response.StatusCode, body);
                }

                var system = AzureDevOpsSerializer.Deserialize<ServerSystemException>(body ?? string.Empty);
                if (system?.Message is not null)
                {
                    return new AzureDevOpsRequestException(system.Message, response.StatusCode, body);
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // Corpo non JSON: si ricade sul messaggio generico.
            }
        }
        else if (!string.IsNullOrEmpty(body))
        {
            errorMessage = body + "  ";
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return new AzureDevOpsAuthenticationException(
                $"{errorMessage}The requested resource requires user authentication: {request.RequestUri}", response.StatusCode, body);
        }

        return new AzureDevOpsRequestException(
            $"{errorMessage}Operation returned a {(int)response.StatusCode} status code.", response.StatusCode, body);
    }

    private async Task<(ApiResourceLocation Location, string? DeploymentUrl)> FindLocationAsync(string locationId, CancellationToken cancellationToken)
    {
        var location = await GetLocationAsync(NormalizedUrl, Config.BaseUrl, locationId, cancellationToken).ConfigureAwait(false);
        if (location is not null)
        {
            return (location, null);
        }

        var deploymentUrl = GetDeploymentUrl();
        if (deploymentUrl is not null)
        {
            location = await GetLocationAsync(deploymentUrl.ToLowerInvariant(), deploymentUrl, locationId, cancellationToken).ConfigureAwait(false);
            if (location is not null)
            {
                return (location, deploymentUrl);
            }
        }

        throw new AzureDevOpsException($"API resource location {locationId} is not registered on {Config.BaseUrl}.");
    }

    private string? GetDeploymentUrl()
    {
        var trimmed = Config.BaseUrl.TrimEnd('/');
        var position = trimmed.LastIndexOf('/');
        if (position > 0)
        {
            var candidate = trimmed.Substring(0, position);
            if (candidate.IndexOf("://", StringComparison.Ordinal) > 0)
            {
                return candidate;
            }
        }

        return null;
    }

    private async Task<ApiResourceLocation?> GetLocationAsync(string cacheKey, string url, string locationId, CancellationToken cancellationToken)
    {
        if (!LocationsCache.TryGetValue(cacheKey, out var locations))
        {
            locations = await FetchLocationsAsync(url, cancellationToken).ConfigureAwait(false);
            LocationsCache[cacheKey] = locations;
        }

        return locations.FirstOrDefault(l => string.Equals(l.Id, locationId, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<IReadOnlyList<ApiResourceLocation>> FetchLocationsAsync(string url, CancellationToken cancellationToken)
    {
        var optionsUri = url.TrimEnd('/') + "/_apis";
        using var request = new HttpRequestMessage(HttpMethod.Options, optionsUri);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        ApplyCommonHeaders(request);

        using var response = await SendCoreAsync(request, cancellationToken).ConfigureAwait(false);
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var locations = AzureDevOpsSerializer.DeserializeList<ApiResourceLocation>(json);
        if (locations.Count == 0 && string.IsNullOrWhiteSpace(json))
        {
            throw new AzureDevOpsException($"Failed to retrieve resource locations from: {optionsUri}");
        }

        return locations;
    }

    /// <summary>Flusso di risposta che rilascia anche il messaggio HTTP quando viene chiuso.</summary>
    private sealed class ResponseStream : Stream
    {
        private readonly Stream _inner;
        private readonly HttpResponseMessage _response;

        public ResponseStream(Stream inner, HttpResponseMessage response)
        {
            _inner = inner;
            _response = response;
        }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => _inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => _inner.Length;
        public override long Position { get => _inner.Position; set => _inner.Position = value; }
        public override void Flush() => _inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => _inner.ReadAsync(buffer, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
                _response.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
