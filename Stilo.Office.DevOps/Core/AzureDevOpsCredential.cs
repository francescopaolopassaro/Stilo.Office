using System.Net.Http.Headers;
using System.Text;

namespace Stilo.Office.DevOps;

public abstract class AzureDevOpsCredential
{
    public abstract void Apply(HttpRequestMessage request);
}

public sealed class PersonalAccessTokenCredential : AzureDevOpsCredential
{
    private readonly AuthenticationHeaderValue _header;

    public PersonalAccessTokenCredential(string personalAccessToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(personalAccessToken);

        var encoded = Convert.ToBase64String(Encoding.ASCII.GetBytes("PAT:" + personalAccessToken));
        _header = new AuthenticationHeaderValue("Basic", encoded);
    }

    public override void Apply(HttpRequestMessage request)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.Authorization = _header;
    }
}

public sealed class BasicAuthenticationCredential : AzureDevOpsCredential
{
    private readonly AuthenticationHeaderValue _header;

    public BasicAuthenticationCredential(string userName, string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ArgumentNullException.ThrowIfNull(password);

        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userName}:{password}"));
        _header = new AuthenticationHeaderValue("Basic", encoded);
    }

    public override void Apply(HttpRequestMessage request)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.Authorization = _header;
    }
}

public sealed class BearerTokenCredential : AzureDevOpsCredential
{
    private readonly AuthenticationHeaderValue _header;

    public BearerTokenCredential(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        _header = new AuthenticationHeaderValue("Bearer", token);
    }

    public override void Apply(HttpRequestMessage request)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.Authorization = _header;
    }
}
