namespace Stilo.Office.Project;

/// <summary>How the schedule reacts when duration, work or people change.</summary>
public enum TaskType { FixedUnits, FixedDuration, FixedWork }

public sealed class BaselineDates
{
    public DateTime Start { get; set; }
    public DateTime Finish { get; set; }
}

public enum CustomFieldKind { Text, Number, Date, Flag }

public sealed class CustomField
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public CustomFieldKind Kind { get; set; }
}

/// <summary>A saved way of looking at the tasks: what to show. Empty criteria show everything.</summary>
public sealed class SavedView
{
    public string Name { get; set; } = "";
    public string? Text { get; set; }
    public bool OnlyCritical { get; set; }
    public bool OnlyLate { get; set; }
    public bool HideCompleted { get; set; }
    public int? ResourceId { get; set; }
    public int? CustomFieldId { get; set; }
    public string? CustomValue { get; set; }

    public bool IsEmpty => string.IsNullOrWhiteSpace(Text) && !OnlyCritical && !OnlyLate && !HideCompleted && ResourceId == null && string.IsNullOrWhiteSpace(CustomValue);

    public bool Matches(ProjectPlan p, ProjectTask t)
    {
        if (!string.IsNullOrWhiteSpace(Text) && !t.Name.Contains(Text.Trim(), StringComparison.OrdinalIgnoreCase) && !(t.Notes ?? "").Contains(Text.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
        if (OnlyCritical && !t.IsCritical) return false;
        if (OnlyLate && !(t.Finish.Date < p.Today && !t.IsComplete)) return false;
        if (HideCompleted && t.IsComplete) return false;
        if (ResourceId is { } r && !t.IsSummary && t.Assignments.All(a => a.ResourceId != r)) return false;
        if (!string.IsNullOrWhiteSpace(CustomValue) && CustomFieldId is { } f && !(t.Custom.TryGetValue(f, out var v) && v.Contains(CustomValue.Trim(), StringComparison.OrdinalIgnoreCase))) return false;
        return true;
    }

    /// <summary>The tasks that match, plus their parents so the outline stays readable.</summary>
    public List<ProjectTask> Apply(ProjectPlan p, IEnumerable<ProjectTask> tasks)
    {
        var list = tasks.ToList();
        if (IsEmpty) return list;
        var keep = new HashSet<int>(list.Where(t => !t.IsSummary && Matches(p, t)).Select(t => t.Id));
        foreach (var t in list.Where(t => t.IsSummary && Matches(p, t) && !string.IsNullOrWhiteSpace(Text))) keep.Add(t.Id);
        foreach (var id in keep.ToList())
            for (var cur = p.Find(id); cur?.ParentId is { } pid; cur = p.Find(pid)) keep.Add(pid);
        return list.Where(t => keep.Contains(t.Id)).ToList();
    }
}

public static class Baselines
{
    public const int Max = 10;

    public static bool IsSet(ProjectPlan p, int n) => n == 0 ? p.Tasks.Any(t => t.BaselineStart != null) : p.Tasks.Any(t => t.Baselines.ContainsKey(n));

    public static void Set(ProjectPlan p, int n)
    {
        if (n < 0 || n > Max) throw new ArgumentOutOfRangeException(nameof(n));
        p.Schedule();
        foreach (var t in p.Tasks)
            if (n == 0) { t.BaselineStart = t.Start; t.BaselineFinish = t.Finish; }
            else t.Baselines[n] = new BaselineDates { Start = t.Start, Finish = t.Finish };
    }

    public static void Clear(ProjectPlan p, int n)
    {
        if (n < 0 || n > Max) return;
        foreach (var t in p.Tasks)
            if (n == 0) { t.BaselineStart = null; t.BaselineFinish = null; } else t.Baselines.Remove(n);
    }

    public static (DateTime Start, DateTime Finish)? Of(ProjectTask t, int n) =>
        n == 0 ? (t.BaselineStart is { } s && t.BaselineFinish is { } f ? (s, f) : null) : t.Baselines.TryGetValue(n, out var b) ? (b.Start, b.Finish) : null;

    /// <summary>Working-day slip of the finish against a baseline (positive = late).</summary>
    public static int? FinishSlip(ProjectPlan p, ProjectTask t, int n)
    {
        if (Of(t, n) is not { } b) return null;
        var days = p.Calendar.WorkingDaysBetween(b.Finish.Date < t.Finish.Date ? b.Finish : t.Finish, b.Finish.Date < t.Finish.Date ? t.Finish : b.Finish);
        return b.Finish.Date < t.Finish.Date ? days : -days;
    }
}

public static class Subprojects
{
    /// <summary>Copies another plan under a new summary task. People are matched by name (new ones are added). The link stays so it can be refreshed.</summary>
    public static ProjectTask Insert(ProjectPlan host, ProjectPlan sub, string path)
    {
        var summary = new ProjectTask { Id = ProjectPlan.NextId(host.Tasks.Select(t => t.Id)), Name = sub.Name, OutlineLevel = 1, SubprojectPath = path };
        host.Tasks.Add(summary);
        Copy(host, sub, summary);
        host.Renumber(); host.Schedule();
        return summary;
    }

    private static void Copy(ProjectPlan host, ProjectPlan sub, ProjectTask summary)
    {
        sub.Schedule();
        var map = new Dictionary<int, int>();
        var next = ProjectPlan.NextId(host.Tasks.Select(t => t.Id));
        foreach (var t in sub.Tasks) map[t.Id] = next++;
        foreach (var t in sub.Tasks)
        {
            var c = new ProjectTask
            {
                Id = map[t.Id], Name = t.Name, OutlineLevel = t.OutlineLevel + 1, DurationDays = t.DurationDays, PercentComplete = t.PercentComplete,
                Constraint = t.Constraint, ConstraintDate = t.ConstraintDate, Deadline = t.Deadline, Notes = t.Notes, Type = t.Type, FixedWorkHours = t.FixedWorkHours,
            };
            foreach (var d in t.Predecessors) if (map.TryGetValue(d.TaskId, out var np)) c.Predecessors.Add(d with { TaskId = np });
            foreach (var a in t.Assignments)
            {
                var who = sub.Resources.FirstOrDefault(r => r.Id == a.ResourceId); if (who == null) continue;
                var mine = host.Resources.FirstOrDefault(r => string.Equals(r.Name, who.Name, StringComparison.OrdinalIgnoreCase)) ?? host.AddResource(who.Name);
                c.Assignments.Add(new Assignment(mine.Id, a.Units));
            }
            host.Tasks.Add(c);
        }
        if (sub.Start > host.Start && summary.ConstraintDate == null) { summary.Constraint = ConstraintType.StartNoEarlierThan; summary.ConstraintDate = sub.Start; }
    }

    /// <summary>Replaces the children of a linked summary with the current content of the file.</summary>
    public static bool Refresh(ProjectPlan host, ProjectTask summary)
    {
        if (summary.SubprojectPath is not { } path || !File.Exists(path)) return false;
        var sub = ProjectFile.Load(path);
        var i = host.Tasks.IndexOf(summary); if (i < 0) return false;
        host.Schedule();
        var end = host.SubtreeEnd(i);
        host.Tasks.RemoveRange(i + 1, end - i);
        summary.Name = sub.Name;
        Copy(host, sub, summary);
        // the copied tasks were appended at the end: move them right under the summary
        var added = host.Tasks.Skip(host.Tasks.Count - sub.Tasks.Count).ToList();
        host.Tasks.RemoveRange(host.Tasks.Count - sub.Tasks.Count, sub.Tasks.Count);
        host.Tasks.InsertRange(i + 1, added);
        host.Renumber(); host.Schedule();
        return true;
    }
}
