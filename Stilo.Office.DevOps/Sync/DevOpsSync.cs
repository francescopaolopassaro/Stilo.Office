using System.Globalization;
using Stilo.Office.Project;

namespace Stilo.Office.DevOps.Sync;

public enum SyncKind { NewRemote, NewLocal, Changed, Conflict }

public sealed class FieldChange
{
    public SyncField Field { get; init; }
    public string Local { get; init; } = "";
    public string Remote { get; init; } = "";
    public bool LocalChanged { get; init; }
    public bool RemoteChanged { get; init; }
    public object? LocalValue { get; init; }
    public object? RemoteValue { get; init; }
}

/// <summary>One line of the synchronisation panel: a work item or a task, and what differs. The user ticks what to receive and what to send.</summary>
public sealed class SyncItem
{
    public SyncKind Kind { get; init; }
    public ProjectTask? Task { get; init; }
    public RemoteItem? Remote { get; init; }
    public List<FieldChange> Fields { get; init; } = new();
    public bool Receive { get; set; }
    public bool Send { get; set; }
    public string Title => Task?.Name ?? Remote?.Title ?? "";
    public bool CanReceive => Kind == SyncKind.NewRemote || Fields.Any(f => f.RemoteChanged);
    public bool CanSend => Kind == SyncKind.NewLocal || Fields.Any(f => f.LocalChanged);
}

public sealed class SyncResult
{
    public int Created, Received, Sent, CreatedRemote;
    public List<string> Errors { get; } = new();
}

public static class DevOpsSync
{
    // ── categories ──
    public static string CategoryOfPercent(double percent) => percent >= 100 ? "completed" : percent > 0 ? "inprogress" : "proposed";
    public static string Normalise(string? category) => category switch { "resolved" => "inprogress", "inprogress" => "inprogress", "completed" => "completed", _ => "proposed" };

    private static double HoursOf(ProjectPlan p, ProjectTask t) => Math.Round(t.DurationDays * p.Calendar.HoursPerDay, 2);
    private static string? Assignee(ProjectPlan p, ProjectTask t) => t.Assignments.Select(a => p.Resources.FirstOrDefault(r => r.Id == a.ResourceId)?.Name).FirstOrDefault(n => n != null);
    private static bool Same(string? a, string? b) => string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
    private static bool SameHours(double? a, double? b) => Math.Abs((a ?? 0) - (b ?? 0)) < 0.01;
    private static bool SameDate(DateTime? a, DateTime? b) => a?.Date == b?.Date;
    private static string D(DateTime? d) => d?.ToString("d", CultureInfo.CurrentCulture) ?? "–";
    private static string H(double? h) => h == null ? "–" : h.Value.ToString("0.##", CultureInfo.CurrentCulture) + " h";

    private static string Label(string? c) => c ?? "–";

    /// <summary>Three-way comparison: the plan, the remote items and the snapshot taken at the last sync.</summary>
    public static List<SyncItem> Compare(ProjectPlan p, IReadOnlyList<RemoteItem> remote)
    {
        p.Schedule();
        var dates = p.DevOps?.SyncDates == true;
        var byId = remote.ToDictionary(r => r.Id);
        var linked = p.Tasks.Where(t => t.DevOpsId != null).ToDictionary(t => t.DevOpsId!.Value);
        var items = new List<SyncItem>();

        foreach (var r in remote.Where(r => r.Category != "removed" && !linked.ContainsKey(r.Id)))
            items.Add(new SyncItem { Kind = SyncKind.NewRemote, Remote = r, Receive = true });

        foreach (var t in p.Tasks)
        {
            if (t.DevOpsId is not { } id)
            {
                items.Add(new SyncItem { Kind = SyncKind.NewLocal, Task = t });
                continue;
            }
            if (!byId.TryGetValue(id, out var r) || r.Category == "removed") continue;
            var b = t.DevOpsBase ?? new DevOpsSnapshot { Rev = r.Rev, Title = r.Title, Category = Normalise(r.Category), EstimateHours = r.EstimateHours, Assignee = r.AssignedToName, Start = r.Start, Finish = r.Finish };
            var fields = new List<FieldChange>();

            void Add(SyncField f, string local, string rem, bool lc, bool rc, object? lv, object? rv)
            {
                if (lc || rc) fields.Add(new FieldChange { Field = f, Local = local, Remote = rem, LocalChanged = lc, RemoteChanged = rc, LocalValue = lv, RemoteValue = rv });
            }

            var lcat = CategoryOfPercent(t.PercentComplete); var rcat = Normalise(r.Category);
            if (lcat != rcat)
                Add(SyncField.Title, "", "", false, false, null, null);   // placeholder removed below (keeps the structure symmetrical)
            fields.Clear();

            if (!Same(t.Name, r.Title)) Add(SyncField.Title, t.Name, r.Title, !Same(t.Name, b.Title), !Same(r.Title, b.Title), t.Name, r.Title);
            if (lcat != rcat) Add(SyncField.Status, Label(lcat), Label(rcat), lcat != b.Category, rcat != b.Category, lcat, rcat);
            if (!t.IsSummary && (r.EstimateHours != null || b.EstimateHours != null || t.DurationDays > 0))
            {
                var lh = HoursOf(p, t);
                if (!SameHours(lh, r.EstimateHours)) Add(SyncField.Estimate, H(lh), H(r.EstimateHours), !SameHours(lh, b.EstimateHours), !SameHours(r.EstimateHours, b.EstimateHours), lh, r.EstimateHours);
            }
            var la = Assignee(p, t);
            if (!Same(la, r.AssignedToName) && !(la != null && p.Resources.Any(x => Same(x.Name, la) && x.Email != null && Same(x.Email, r.AssignedToUnique))))
                Add(SyncField.Assignee, la ?? "–", r.AssignedToName ?? "–", !Same(la, b.Assignee), !Same(r.AssignedToName, b.Assignee), la, r.AssignedToName);
            if (dates)
            {
                if (!SameDate(t.Start, r.Start) && !t.IsSummary) Add(SyncField.Start, D(t.Start), D(r.Start), !SameDate(t.Start, b.Start), !SameDate(r.Start, b.Start), t.Start, r.Start);
                if (!SameDate(t.Finish, r.Finish) && !t.IsSummary) Add(SyncField.Finish, D(t.Finish), D(r.Finish), !SameDate(t.Finish, b.Finish), false, t.Finish, r.Finish);   // the finish comes from the schedule: send only
            }
            if (fields.Count == 0) continue;
            var conflict = fields.Any(f => f.LocalChanged && f.RemoteChanged);
            var onlyRemote = fields.All(f => !f.LocalChanged);
            items.Add(new SyncItem { Kind = conflict ? SyncKind.Conflict : SyncKind.Changed, Task = t, Remote = r, Fields = fields, Receive = onlyRemote });
        }
        return items;
    }

    // ── receiving ──

    private static ProjectResource FindOrAddPerson(ProjectPlan p, RemoteItem r)
    {
        var name = r.AssignedToName ?? r.AssignedToUnique ?? "";
        var found = p.Resources.FirstOrDefault(x => Same(x.Name, name) || (x.Email != null && Same(x.Email, r.AssignedToUnique)));
        if (found != null) return found;
        var n = p.AddResource(name);
        n.Email = r.AssignedToUnique;
        return n;
    }

    private static void SetAssignee(ProjectPlan p, ProjectTask t, RemoteItem r)
    {
        t.Assignments.Clear();
        if (string.IsNullOrWhiteSpace(r.AssignedToName) && string.IsNullOrWhiteSpace(r.AssignedToUnique)) return;
        t.Assignments.Add(new Assignment(FindOrAddPerson(p, r).Id));
    }

    private static double PercentFor(string category, double current) => category switch
    {
        "completed" => 100,
        "proposed" => 0,
        _ => current is > 0 and < 100 ? current : 50,
    };

    private static DevOpsSnapshot SnapshotOf(ProjectPlan p, ProjectTask t, RemoteItem r) => new()
    {
        Rev = r.Rev, Title = r.Title, Category = Normalise(r.Category), EstimateHours = r.EstimateHours, Assignee = r.AssignedToName, Start = r.Start, Finish = r.Finish,
    };

    private static void ApplyField(ProjectPlan p, ProjectTask t, RemoteItem r, SyncField f)
    {
        switch (f)
        {
            case SyncField.Title: t.Name = r.Title; break;
            case SyncField.Status: t.PercentComplete = PercentFor(Normalise(r.Category), t.PercentComplete); break;
            case SyncField.Estimate: if (!t.IsSummary) t.DurationDays = Math.Round((r.EstimateHours ?? 0) / p.Calendar.HoursPerDay, 2); break;
            case SyncField.Assignee: SetAssignee(p, t, r); break;
            case SyncField.Start: if (r.Start is { } s) { t.Constraint = ConstraintType.StartNoEarlierThan; t.ConstraintDate = s.Date; } break;
        }
    }

    private static void ReceiveChange(ProjectPlan p, SyncItem it)
    {
        var t = it.Task!; var r = it.Remote!;
        var b = t.DevOpsBase ?? SnapshotOf(p, t, r);
        foreach (var f in it.Fields.Where(f => f.RemoteChanged || it.Kind == SyncKind.Conflict && f.Field != SyncField.Finish))
        {
            ApplyField(p, t, r, f.Field);
            switch (f.Field)
            {
                case SyncField.Title: b.Title = r.Title; break;
                case SyncField.Status: b.Category = Normalise(r.Category); break;
                case SyncField.Estimate: b.EstimateHours = r.EstimateHours; break;
                case SyncField.Assignee: b.Assignee = r.AssignedToName; break;
                case SyncField.Start: b.Start = r.Start; break;
            }
        }
        b.Rev = r.Rev;
        t.DevOpsBase = b;
    }

    /// <summary>Brings the ticked work items into the plan.</summary>
    public static int Receive(ProjectPlan p, IEnumerable<SyncItem> items, IReadOnlyList<RemoteItem> all)
    {
        var chosen = items.Where(i => i.Receive).ToList();
        var count = 0;
        foreach (var it in chosen.Where(i => i.Kind != SyncKind.NewRemote)) { ReceiveChange(p, it); count++; }

        // new items: parents first, placed under their parent when it exists in the plan
        var news = chosen.Where(i => i.Kind == SyncKind.NewRemote).Select(i => i.Remote!).ToList();
        var pending = news.ToDictionary(r => r.Id);
        var created = new Dictionary<int, ProjectTask>();
        foreach (var t in p.Tasks.Where(t => t.DevOpsId != null)) created[t.DevOpsId!.Value] = t;

        void Create(RemoteItem r, HashSet<int> guard)
        {
            if (created.ContainsKey(r.Id) || !guard.Add(r.Id)) return;
            if (r.ParentId is { } pid && pending.TryGetValue(pid, out var parentRemote)) Create(parentRemote, guard);
            var task = new ProjectTask
            {
                Id = ProjectPlan.NextId(p.Tasks.Select(x => x.Id)), Name = r.Title, DurationDays = r.EstimateHours is { } h && h > 0 ? Math.Round(h / p.Calendar.HoursPerDay, 2) : 1,
                OutlineLevel = 1, DevOpsId = r.Id,
            };
            task.PercentComplete = PercentFor(Normalise(r.Category), 0);
            SetAssignee(p, task, r);
            if (p.DevOps?.SyncDates == true && r.Start is { } s) { task.Constraint = ConstraintType.StartNoEarlierThan; task.ConstraintDate = s.Date; }
            task.DevOpsBase = SnapshotOf(p, task, r);
            var index = p.Tasks.Count;
            if (r.ParentId is { } pp && created.TryGetValue(pp, out var parent))
            {
                var pi = p.Tasks.IndexOf(parent);
                index = p.SubtreeEnd(pi) + 1;
                task.OutlineLevel = parent.OutlineLevel + 1;
            }
            p.Tasks.Insert(index, task);
            created[r.Id] = task;
            count++;
        }
        foreach (var r in news.OrderBy(r => r.Id)) Create(r, new HashSet<int>());

        // dependencies between tasks that now exist
        foreach (var r in news)
            foreach (var pred in r.Predecessors)
                if (created.TryGetValue(pred, out var pt) && created.TryGetValue(r.Id, out var self) && pt != self && !self.Predecessors.Any(d => d.TaskId == pt.Id))
                    self.Predecessors.Add(new Dependency(pt.Id, DependencyType.FinishToStart, 0));
        p.Renumber();
        p.Schedule();
        return count;
    }

    // ── sending ──

    private static string TypeFor(ProjectPlan p, ProjectTask t) => t.IsSummary ? p.DevOps?.SummaryType ?? "Feature" : p.DevOps?.TaskType ?? "Task";

    /// <summary>Sends the ticked tasks to the tracker: new tasks become work items, changed fields are written back.</summary>
    public static async Task<SyncResult> SendAsync(ProjectPlan p, IEnumerable<SyncItem> items, IWorkItemStore store, CancellationToken ct = default)
    {
        var result = new SyncResult();
        var chosen = items.Where(i => i.Send).ToList();
        p.Schedule();

        foreach (var it in chosen.Where(i => i.Kind != SyncKind.NewLocal))
        {
            var t = it.Task!; var r = it.Remote!;
            try
            {
                var changes = new RemoteChanges();
                var fields = it.Fields.Where(f => f.LocalChanged || it.Kind == SyncKind.Conflict).ToList();
                foreach (var f in fields)
                    changes.Values[f.Field] = f.Field switch
                    {
                        SyncField.Title => t.Name,
                        SyncField.Status => CategoryOfPercent(t.PercentComplete),
                        SyncField.Estimate => HoursOf(p, t),
                        SyncField.Assignee => AssigneeUnique(p, t),
                        SyncField.Start => t.Start.Date,
                        _ => t.Finish.Date,
                    };
                if (changes.IsEmpty) continue;
                var updated = await store.UpdateAsync(r, changes, ct).ConfigureAwait(false);
                var b = t.DevOpsBase ?? SnapshotOf(p, t, r);
                foreach (var f in fields)
                    switch (f.Field)
                    {
                        case SyncField.Title: b.Title = t.Name; break;
                        case SyncField.Status: b.Category = CategoryOfPercent(t.PercentComplete); break;
                        case SyncField.Estimate: b.EstimateHours = HoursOf(p, t); break;
                        case SyncField.Assignee: b.Assignee = Assignee(p, t); break;
                        case SyncField.Start: b.Start = t.Start.Date; break;
                        case SyncField.Finish: b.Finish = t.Finish.Date; break;
                    }
                b.Rev = updated.Rev;
                t.DevOpsBase = b;
                result.Sent++;
            }
            catch (Exception ex) { result.Errors.Add($"{t.Name}: {ex.Message}"); }
        }

        // new work items in outline order, so a parent exists before its children
        foreach (var it in chosen.Where(i => i.Kind == SyncKind.NewLocal).OrderBy(i => p.Tasks.IndexOf(i.Task!)))
        {
            var t = it.Task!;
            try
            {
                var index = p.Tasks.IndexOf(t);
                var parent = t.ParentId is { } pid ? p.Find(pid) : null;
                var neu = new NewRemoteItem
                {
                    Type = TypeFor(p, t), Title = t.Name, Category = CategoryOfPercent(t.PercentComplete), ParentId = parent?.DevOpsId,
                    EstimateHours = t.IsSummary ? null : HoursOf(p, t), AssignedToUnique = AssigneeUnique(p, t),
                    Start = p.DevOps?.SyncDates == true && !t.IsSummary ? t.Start.Date : null, Finish = p.DevOps?.SyncDates == true && !t.IsSummary ? t.Finish.Date : null,
                };
                foreach (var d in t.Predecessors)
                    if (p.Find(d.TaskId)?.DevOpsId is { } pd) neu.Predecessors.Add(pd);
                var created = await store.CreateAsync(neu, ct).ConfigureAwait(false);
                t.DevOpsId = created.Id;
                t.DevOpsBase = new DevOpsSnapshot { Rev = created.Rev, Title = t.Name, Category = CategoryOfPercent(t.PercentComplete), EstimateHours = neu.EstimateHours, Assignee = Assignee(p, t), Start = neu.Start, Finish = neu.Finish };
                result.CreatedRemote++;
            }
            catch (Exception ex) { result.Errors.Add($"{t.Name}: {ex.Message}"); }
        }
        if (p.DevOps != null) p.DevOps.LastSync = DateTime.Now;
        return result;
    }

    private static string? AssigneeUnique(ProjectPlan p, ProjectTask t)
    {
        var res = t.Assignments.Select(a => p.Resources.FirstOrDefault(r => r.Id == a.ResourceId)).FirstOrDefault(r => r != null);
        return res == null ? null : string.IsNullOrWhiteSpace(res.Email) ? res.Name : res.Email;
    }

    /// <summary>Receives and sends what the user ticked.</summary>
    public static async Task<SyncResult> ApplyAsync(ProjectPlan p, IReadOnlyList<SyncItem> items, IReadOnlyList<RemoteItem> all, IWorkItemStore store, CancellationToken ct = default)
    {
        var received = Receive(p, items, all);
        var result = await SendAsync(p, items, store, ct).ConfigureAwait(false);
        result.Received = received;
        if (p.DevOps != null) p.DevOps.LastSync = DateTime.Now;
        return result;
    }
}
