using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Stilo.Office.Project;

namespace Stilo.Office.DevOps.Sync;

public sealed record TeamMember(string Name, string? Unique);
public sealed record TeamInfo(string Name, IReadOnlyList<TeamMember> Members);

/// <summary>Read-only look at an Azure DevOps organization: its projects and, per project, its teams with their members.</summary>
public sealed class DevOpsCatalog : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _org;

    public DevOpsCatalog(string organization, string token)
    {
        _org = organization.TrimEnd('/');
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes(":" + token)));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("StiloOffice");
    }

    private async Task<JsonElement> GetAsync(string path, CancellationToken ct)
    {
        using var res = await _http.GetAsync(_org + path, ct).ConfigureAwait(false);
        if (res.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden) throw new UnauthorizedAccessException((int)res.StatusCode + "");
        res.EnsureSuccessStatusCode();
        var text = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!text.TrimStart().StartsWith('{')) throw new InvalidOperationException("Not a JSON answer: check the organization URL and the token.");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    public async Task<IReadOnlyList<string>> ProjectsAsync(CancellationToken ct = default)
    {
        var d = await GetAsync("/_apis/projects?api-version=7.1&$top=500", ct).ConfigureAwait(false);
        return d.GetProperty("value").EnumerateArray().Select(p => p.GetProperty("name").GetString() ?? "").Where(n => n.Length > 0).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<IReadOnlyList<TeamInfo>> TeamsAsync(string project, CancellationToken ct = default)
    {
        var p = Uri.EscapeDataString(project);
        var d = await GetAsync($"/_apis/projects/{p}/teams?api-version=7.1&$top=200", ct).ConfigureAwait(false);
        var list = new List<TeamInfo>();
        foreach (var t in d.GetProperty("value").EnumerateArray())
        {
            var id = t.GetProperty("id").GetString()!; var name = t.GetProperty("name").GetString() ?? id;
            var members = new List<TeamMember>();
            try
            {
                var m = await GetAsync($"/_apis/projects/{p}/teams/{id}/members?api-version=7.1&$top=500", ct).ConfigureAwait(false);
                foreach (var x in m.GetProperty("value").EnumerateArray())
                {
                    var i = x.GetProperty("identity");
                    var dn = i.TryGetProperty("displayName", out var a) ? a.GetString() : null;
                    var un = i.TryGetProperty("uniqueName", out var b) ? b.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(dn)) members.Add(new TeamMember(dn!, un));
                }
            }
            catch (UnauthorizedAccessException) { }
            list.Add(new TeamInfo(name, members));
        }
        return list;
    }

    public void Dispose() => _http.Dispose();
}

/// <summary>What the user ticked for one DevOps project: its work items and the people of the chosen teams.</summary>
public sealed class ImportSelection
{
    public string ProjectName { get; init; } = "";
    public List<RemoteItem> Items { get; init; } = new();
    public List<TeamMember> People { get; init; } = new();
}

public static class DevOpsImport
{
    /// <summary>Adds one summary task named after the DevOps project, with the chosen items below it (hierarchy, people, estimate, status, dependencies), and the people of the chosen teams as resources. Items already in the plan are skipped.</summary>
    public static int Apply(ProjectPlan p, ImportSelection s)
    {
        foreach (var m in s.People)
            if (!p.Resources.Any(r => string.Equals(r.Name, m.Name, StringComparison.OrdinalIgnoreCase) || (m.Unique != null && string.Equals(r.Email, m.Unique, StringComparison.OrdinalIgnoreCase))))
                p.AddResource(m.Name).Email = m.Unique;

        var before = p.Tasks.Count;
        var items = s.Items.Select(r => new SyncItem { Kind = SyncKind.NewRemote, Remote = r, Receive = true }).ToList();
        var created = DevOpsSync.Receive(p, items, s.Items);
        if (created > 0 && p.Tasks.Count > before)
        {
            var summary = new ProjectTask { Id = ProjectPlan.NextId(p.Tasks.Select(x => x.Id)), Name = s.ProjectName, DurationDays = 1, OutlineLevel = 1 };
            for (var i = before; i < p.Tasks.Count; i++) p.Tasks[i].OutlineLevel++;
            p.Tasks.Insert(before, summary);
            p.Renumber(); p.Schedule();
        }
        return created;
    }
}
