using System.Collections.Concurrent;
using System.Reflection;

namespace Stilo.Office.DevOps;

/// <summary>
/// Punto d'ingresso: dato l'URL dell'organizzazione risolve, per ogni area API, l'URL giusto
/// (le aree di Azure DevOps vivono su host diversi) e restituisce il client gia' configurato.
/// </summary>
public sealed class Connection
{
    private const string SpsUrl = "https://app.vssps.visualstudio.com";
    private static readonly ConcurrentDictionary<string, ResourceAreaInfo> DeploymentAreas = new();

    private readonly AzureDevOpsCredential? _credentials;
    private readonly HttpClient? _http;
    private readonly string? _userAgent;
    private readonly ConcurrentDictionary<Type, VssClient> _clients = new();
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IReadOnlyList<ResourceAreaInfo>? _resourceAreas;

    public Connection(string baseUrl, AzureDevOpsCredential? credentials = null, string? userAgent = null, HttpClient? httpClient = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);
        BaseUrl = baseUrl;
        _credentials = credentials;
        _userAgent = userAgent;
        _http = httpClient;
    }

    public string BaseUrl { get; }

    /// <summary>Verifica le credenziali interrogando il server (rilegge le resource area).</summary>
    public async Task AuthenticateAsync(CancellationToken cancellationToken = default)
    {
        await GetResourceAreasAsync(force: true, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Restituisce (e mette in cache) il client dell'area <typeparamref name="TClient"/>.</summary>
    public async Task<TClient> GetClientAsync<TClient>(CancellationToken cancellationToken = default)
        where TClient : VssClient
    {
        if (_clients.TryGetValue(typeof(TClient), out var cached))
        {
            return (TClient)cached;
        }

        var url = await GetUrlForClientAsync(typeof(TClient), cancellationToken).ConfigureAwait(false);
        var client = (TClient)Activator.CreateInstance(typeof(TClient), url, _credentials, _http)!;
        client.AddUserAgent(_userAgent);
        return (TClient)_clients.GetOrAdd(typeof(TClient), client);
    }

    private async Task<string> GetUrlForClientAsync(Type clientType, CancellationToken cancellationToken)
    {
        var areaId = clientType.GetCustomAttribute<ResourceAreaAttribute>()?.AreaId;
        if (areaId is null)
        {
            return BaseUrl;
        }

        var areas = await GetResourceAreasAsync(force: false, cancellationToken).ConfigureAwait(false);
        if (areas.Count == 0)
        {
            // Server on-premises: l'elenco e' vuoto e tutto vive sull'URL base.
            return BaseUrl;
        }

        var area = areas.FirstOrDefault(a => string.Equals(a.Id, areaId, StringComparison.OrdinalIgnoreCase));
        if (area?.LocationUrl is { } located)
        {
            return EnsureTrusted(located);
        }

        area = await GetDeploymentAreaAsync(areaId, cancellationToken).ConfigureAwait(false);
        return area?.LocationUrl is { } deployed
            ? EnsureTrusted(deployed)
            : throw new AzureDevOpsException($"Could not find information for resource area {areaId} from server: {BaseUrl}");
    }

    /// <summary>
    /// Il server dice a quale indirizzo vive ogni area e la credenziale (PAT o token) viaggia verso quell'indirizzo. Un server
    /// sbagliato o compromesso non deve poterla dirottare altrove: si accetta solo HTTPS e solo lo stesso host dell'organizzazione
    /// o un dominio Azure DevOps (visualstudio.com, azure.com). Un server on-premises risponde con elenco vuoto e non passa di qui.
    /// </summary>
    internal string EnsureTrusted(string location)
    {
        if (!Uri.TryCreate(location, UriKind.Absolute, out var target) || !Uri.TryCreate(BaseUrl, UriKind.Absolute, out var origin))
        {
            throw new AzureDevOpsException("UNTRUSTED_LOCATION");
        }

        string host = target.Host.ToLowerInvariant();
        bool sameHost = string.Equals(host, origin.Host, StringComparison.OrdinalIgnoreCase);
        bool microsoft = host.EndsWith(".visualstudio.com", StringComparison.Ordinal) || host.EndsWith(".azure.com", StringComparison.Ordinal)
            || host == "visualstudio.com" || host == "azure.com";

        if (target.Scheme != Uri.UriSchemeHttps && !(sameHost && origin.Scheme == target.Scheme) || !(sameHost || microsoft))
        {
            throw new AzureDevOpsException("UNTRUSTED_LOCATION");
        }

        return location;
    }

    private async Task<IReadOnlyList<ResourceAreaInfo>> GetResourceAreasAsync(bool force, CancellationToken cancellationToken)
    {
        if (_resourceAreas is not null && !force)
        {
            return _resourceAreas;
        }

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_resourceAreas is null || force)
            {
                var client = new ResourceAreaClient(BaseUrl, _credentials, _http);
                _resourceAreas = await client.GetResourceAreasAsync(cancellationToken).ConfigureAwait(false);
            }

            return _resourceAreas;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<ResourceAreaInfo?> GetDeploymentAreaAsync(string areaId, CancellationToken cancellationToken)
    {
        var key = areaId.ToLowerInvariant();
        if (DeploymentAreas.TryGetValue(key, out var known))
        {
            return known;
        }

        var client = new ResourceAreaClient(SpsUrl, _credentials, _http);
        var area = await client.GetResourceAreaAsync(areaId, cancellationToken).ConfigureAwait(false);
        if (area is not null)
        {
            DeploymentAreas[key] = area;
        }

        return area;
    }

    /// <summary>Versione minima del client Location, sufficiente a Connection (evita una dipendenza circolare con le aree generate).</summary>
    private sealed class ResourceAreaClient : VssClient
    {
        private const string LocationId = "e81700f7-3be2-46de-8624-2eb35882fcaa";
        private const string Version = "7.1-preview.1";

        public ResourceAreaClient(string baseUrl, AzureDevOpsCredential? credentials, HttpClient? http)
            : base(baseUrl, credentials, http)
        {
        }

        public async Task<IReadOnlyList<ResourceAreaInfo>> GetResourceAreasAsync(CancellationToken cancellationToken)
        {
            var response = await SendAsync(HttpMethod.Get, LocationId, Version, cancellationToken: cancellationToken).ConfigureAwait(false);
            return await ReadListAsync<ResourceAreaInfo>(response, cancellationToken).ConfigureAwait(false);
        }

        public async Task<ResourceAreaInfo?> GetResourceAreaAsync(string areaId, CancellationToken cancellationToken)
        {
            var route = new Dictionary<string, string> { ["areaId"] = AzureDevOpsUrl.EncodeRouteValue(areaId) };
            var response = await SendAsync(HttpMethod.Get, LocationId, Version, route, cancellationToken: cancellationToken).ConfigureAwait(false);
            return await ReadAsync<ResourceAreaInfo>(response, cancellationToken).ConfigureAwait(false);
        }
    }
}
