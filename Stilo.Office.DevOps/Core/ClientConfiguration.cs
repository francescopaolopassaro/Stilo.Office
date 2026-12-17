namespace Stilo.Office.DevOps;

/// <summary>Configurazione condivisa dai client (equivalente a ClientConfiguration del Python).</summary>
public sealed class ClientConfiguration
{
    public ClientConfiguration(string baseUrl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);
        BaseUrl = baseUrl;
    }

    public string BaseUrl { get; }

    public AzureDevOpsCredential? Credentials { get; set; }

    /// <summary>Intestazioni aggiunte a ogni richiesta.</summary>
    public IDictionary<string, string> AdditionalHeaders { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public IList<string> UserAgents { get; } = new List<string> { "Stilo.Office.DevOps/1.0" };
}

/// <summary>Indica a quale resource area appartiene un client: serve a Connection per risolvere l'URL.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ResourceAreaAttribute : Attribute
{
    public ResourceAreaAttribute(string areaId)
    {
        AreaId = areaId;
    }

    public string AreaId { get; }
}
