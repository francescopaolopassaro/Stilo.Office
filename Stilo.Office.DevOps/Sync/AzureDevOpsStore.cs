using System.Globalization;
using Stilo.Office.DevOps.Api.WorkItemTracking;
using Stilo.Office.Project;

namespace Stilo.Office.DevOps.Sync;

/// <summary>Azure DevOps implementation of the work item store (REST API 7.1, personal access token).</summary>
public sealed class AzureDevOpsStore : IWorkItemStore
{
    private const string FEstimate = "Microsoft.VSTS.Scheduling.OriginalEstimate";
    private const string FStart = "Microsoft.VSTS.Scheduling.StartDate";
    private const string FFinish = "Microsoft.VSTS.Scheduling.TargetDate";
    private static readonly string[] Fields =
    [
        "System.Id", "System.Rev", "System.WorkItemType", "System.Title", "System.State", "System.AssignedTo", "System.Parent",
        "System.AreaPath", "System.IterationPath", FEstimate, FStart, FFinish,
    ];

    private readonly DevOpsLink _link;
    private readonly Connection _connection;
    private readonly Dictionary<string, Dictionary<string, string>> _states = new();
    private readonly bool _dates;

    public AzureDevOpsStore(DevOpsLink link, string personalAccessToken)
    {
        _link = link;
        _dates = link.SyncDates;
        _connection = new Connection(link.Organization.TrimEnd('/'), new PersonalAccessTokenCredential(personalAccessToken), "StiloOffice");
    }

    /// <summary>Checks URL, project and token: throws if something is wrong.</summary>
    public async Task TestAsync(CancellationToken ct = default)
    {
        await _connection.AuthenticateAsync(ct).ConfigureAwait(false);
        var wit = await _connection.GetClientAsync<WorkItemTrackingClient>(ct).ConfigureAwait(false);
        await wit.GetWorkItemTypeAsync(_link.Project, _link.TaskType, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<RemoteItem>> LoadAsync(CancellationToken ct = default)
    {
        var wit = await _connection.GetClientAsync<WorkItemTrackingClient>(ct).ConfigureAwait(false);
        var list = new List<RemoteItem>();
        var last = 0;
        while (true)
        {
            // pages of 5000 ids, so a large project is not cut at the query limit
            var wiql = $"SELECT [System.Id] FROM WorkItems WHERE [System.TeamProject] = '{Esc(_link.Project)}' AND [System.State] <> 'Removed' AND [System.Id] > {last}"
                       + (string.IsNullOrWhiteSpace(_link.AreaPath) ? "" : $" AND [System.AreaPath] UNDER '{Esc(_link.AreaPath!)}'")
                       + " ORDER BY [System.Id]";
            var q = await wit.QueryByWiqlAsync(new Wiql { Query = wiql }, new TeamContext { Project = _link.Project, Team = _link.Team }, top: 5000, cancellationToken: ct).ConfigureAwait(false);
            var ids = q?.WorkItems?.Select(w => w.Id).Where(i => i != null).Select(i => i!.Value).ToList() ?? new List<int>();
            for (var i = 0; i < ids.Count; i += 190)
            {
                var batch = await wit.GetWorkItemsAsync(ids.Skip(i).Take(190), _link.Project, fields: null, expand: "Relations", cancellationToken: ct).ConfigureAwait(false);
                foreach (var w in batch) list.Add(await ToRemoteAsync(wit, w, ct).ConfigureAwait(false));
            }
            if (ids.Count < 5000) break;
            last = ids.Max();
        }
        return list;
    }

    private static string Esc(string s) => s.Replace("'", "''");

    private async Task<RemoteItem> ToRemoteAsync(WorkItemTrackingClient wit, WorkItem w, CancellationToken ct)
    {
        var f = w.Fields ?? new();
        string? Str(string k) => f.TryGetValue(k, out var v) ? v?.ToString() : null;
        var type = Str("System.WorkItemType") ?? "";
        var state = Str("System.State") ?? "";
        var r = new RemoteItem
        {
            Id = w.Id ?? 0, Rev = w.Rev ?? 0, Type = type, Title = Str("System.Title") ?? "", State = state,
            Category = await CategoryAsync(wit, type, state, ct).ConfigureAwait(false),
            EstimateHours = double.TryParse(Str(FEstimate), NumberStyles.Float, CultureInfo.InvariantCulture, out var h) ? h : null,
            Start = Date(Str(FStart)), Finish = Date(Str(FFinish)), IterationPath = Str("System.IterationPath"), Url = w.Url,
        };
        if (f.TryGetValue("System.AssignedTo", out var a) && a != null)
        {
            (r.AssignedToName, r.AssignedToUnique) = IdentityOf(a);
        }
        if (int.TryParse(Str("System.Parent"), out var pid)) r.ParentId = pid;
        foreach (var rel in w.Relations ?? new())
        {
            var id = IdOf(rel.Url);
            if (id == null) continue;
            if (rel.Rel == "System.LinkTypes.Hierarchy-Reverse") r.ParentId = id;
            else if (rel.Rel == "System.LinkTypes.Dependency-Reverse") r.Predecessors.Add(id.Value);
        }
        return r;
    }

    /// <summary>The identity field arrives as a JSON element or as a dictionary depending on the client path; read both, never print the type name.</summary>
    private static (string? Name, string? Unique) IdentityOf(object a)
    {
        static string? Text(object? v) => v switch { null => null, System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.String } e => e.GetString(), System.Text.Json.JsonElement => null, string s => s, _ => null };
        switch (a)
        {
            case System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Object } je:
                return (je.TryGetProperty("displayName", out var dn) ? dn.GetString() : null, je.TryGetProperty("uniqueName", out var un) ? un.GetString() : null);
            case System.Collections.IDictionary d:
            {
                string? Get(string k) { foreach (System.Collections.DictionaryEntry e in d) if (string.Equals(e.Key?.ToString(), k, StringComparison.OrdinalIgnoreCase)) return Text(e.Value); return null; }
                return (Get("displayName"), Get("uniqueName"));
            }
            case string str when str.Length > 0: return (str, null);
            default: return (null, null);
        }
    }

    private static int? IdOf(string? url) => url != null && int.TryParse(url[(url.LastIndexOf('/') + 1)..], out var id) ? id : null;
    private static DateTime? Date(string? s) => DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d.UtcDateTime.Date : null;

    private async Task<Dictionary<string, string>> StatesOfAsync(WorkItemTrackingClient wit, string type, CancellationToken ct)
    {
        if (_states.TryGetValue(type, out var m)) return m;
        m = new(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var s in await wit.GetWorkItemTypeStatesAsync(_link.Project, type, ct).ConfigureAwait(false))
                if (s.Name != null) m[s.Name] = (s.Category ?? "").ToLowerInvariant();
        }
        catch { /* unknown type: fall back on well-known names */ }
        return _states[type] = m;
    }

    private async Task<string> CategoryAsync(WorkItemTrackingClient wit, string type, string state, CancellationToken ct)
    {
        var map = await StatesOfAsync(wit, type, ct).ConfigureAwait(false);
        if (map.TryGetValue(state, out var c)) return c switch { "proposed" => "proposed", "inprogress" => "inprogress", "resolved" => "resolved", "completed" => "completed", "removed" => "removed", _ => "proposed" };
        return state.ToLowerInvariant() switch { "done" or "closed" or "completed" => "completed", "active" or "doing" or "in progress" or "committed" => "inprogress", "removed" => "removed", _ => "proposed" };
    }

    private async Task<string> StateFor(WorkItemTrackingClient wit, string type, string category, CancellationToken ct)
    {
        var map = await StatesOfAsync(wit, type, ct).ConfigureAwait(false);
        var wanted = category == "completed" ? "completed" : category == "inprogress" ? "inprogress" : "proposed";
        var hit = map.FirstOrDefault(kv => kv.Value == wanted).Key;
        return hit ?? wanted switch { "completed" => "Done", "inprogress" => "Active", _ => "New" };
    }

    private static JsonPatchOperation Op(string op, string path, object? value) => new() { Op = op, Path = path, Value = value };

    private static string RelUrl(string org, int id) => $"{org.TrimEnd('/')}/_apis/wit/workItems/{id}";

    public async Task<RemoteItem> CreateAsync(NewRemoteItem item, CancellationToken ct = default)
    {
        var wit = await _connection.GetClientAsync<WorkItemTrackingClient>(ct).ConfigureAwait(false);
        var doc = new List<JsonPatchOperation> { Op("add", "/fields/System.Title", item.Title) };
        if (item.Category != "proposed") doc.Add(Op("add", "/fields/System.State", await StateFor(wit, item.Type, item.Category, ct).ConfigureAwait(false)));
        if (!string.IsNullOrWhiteSpace(item.AssignedToUnique)) doc.Add(Op("add", "/fields/System.AssignedTo", item.AssignedToUnique));
        if (item.EstimateHours is { } h) doc.Add(Op("add", "/fields/" + FEstimate, h));
        if (_dates && item.Start is { } s) doc.Add(Op("add", "/fields/" + FStart, s.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        if (_dates && item.Finish is { } e) doc.Add(Op("add", "/fields/" + FFinish, e.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        if (!string.IsNullOrWhiteSpace(_link.AreaPath)) doc.Add(Op("add", "/fields/System.AreaPath", _link.AreaPath));
        if (item.ParentId is { } p) doc.Add(Op("add", "/relations/-", new { rel = "System.LinkTypes.Hierarchy-Reverse", url = RelUrl(_link.Organization, p) }));
        foreach (var pr in item.Predecessors) doc.Add(Op("add", "/relations/-", new { rel = "System.LinkTypes.Dependency-Reverse", url = RelUrl(_link.Organization, pr) }));
        var w = await wit.CreateWorkItemAsync(doc, _link.Project, item.Type, cancellationToken: ct).ConfigureAwait(false) ?? throw new InvalidOperationException("Empty response");
        return await ToRemoteAsync(wit, w, ct).ConfigureAwait(false);
    }

    public async Task<RemoteItem> UpdateAsync(RemoteItem current, RemoteChanges changes, CancellationToken ct = default)
    {
        var wit = await _connection.GetClientAsync<WorkItemTrackingClient>(ct).ConfigureAwait(false);
        var doc = new List<JsonPatchOperation> { Op("test", "/rev", current.Rev) };   // refuses to overwrite a work item changed after we read it
        foreach (var (field, value) in changes.Values)
            switch (field)
            {
                case SyncField.Title: doc.Add(Op("add", "/fields/System.Title", value)); break;
                case SyncField.Status: doc.Add(Op("add", "/fields/System.State", await StateFor(wit, current.Type, (string)value!, ct).ConfigureAwait(false))); break;
                case SyncField.Estimate: doc.Add(Op("add", "/fields/" + FEstimate, value)); break;
                case SyncField.Assignee: doc.Add(Op(value == null ? "remove" : "add", "/fields/System.AssignedTo", value)); break;
                case SyncField.Start: if (_dates && value is DateTime s) doc.Add(Op("add", "/fields/" + FStart, s.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))); break;
                case SyncField.Finish: if (_dates && value is DateTime e) doc.Add(Op("add", "/fields/" + FFinish, e.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))); break;
            }
        if (doc.Count == 1) return current;
        var w = await wit.UpdateWorkItemAsync(doc, current.Id, _link.Project, cancellationToken: ct).ConfigureAwait(false) ?? throw new InvalidOperationException("Empty response");
        return await ToRemoteAsync(wit, w, ct).ConfigureAwait(false);
    }
}
