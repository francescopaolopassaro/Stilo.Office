namespace Stilo.Office.Project;

public enum AlertLevel { Info, Warning, Critical }

/// <summary>A finding about the project. <see cref="Code"/> selects the message (translated in the UI), <see cref="Args"/> fills it.</summary>
public sealed record Alert(AlertLevel Level, string Code, params object[] Args);

public static class Health
{
    /// <summary>Working days in which a person is assigned more than their capacity.</summary>
    public static Dictionary<int, (int Days, double Peak)> Overloads(ProjectPlan p)
    {
        var load = new Dictionary<int, Dictionary<DateTime, double>>();
        foreach (var t in p.Tasks.Where(t => !t.IsSummary && t.DurationDays > 0 && !t.IsComplete))
            foreach (var a in t.Assignments)
            {
                var m = load.TryGetValue(a.ResourceId, out var x) ? x : load[a.ResourceId] = new();
                var who = p.Resources.FirstOrDefault(r => r.Id == a.ResourceId);
                for (var d = t.Start.Date; d <= t.Finish.Date; d = d.AddDays(1))
                    if (t.IsActiveOn(d) && p.Calendar.IsWorking(d) && (who == null || p.IsWorkingFor(who, d))) m[d] = m.GetValueOrDefault(d) + a.Units;
            }
        var res = new Dictionary<int, (int, double)>();
        foreach (var (id, days) in load)
        {
            var max = p.Resources.FirstOrDefault(r => r.Id == id)?.MaxUnits ?? 1;
            var over = days.Where(kv => kv.Value > max + 1e-9).ToList();
            if (over.Count > 0) res[id] = (over.Count, over.Max(kv => kv.Value));
        }
        return res;
    }

    /// <summary>Working days of the task in which the person is absent.</summary>
    public static int AbsentDays(ProjectPlan p, int resourceId, DateTime from, DateTime to)
    {
        var n = 0;
        for (var d = from.Date; d <= to.Date; d = d.AddDays(1))
            if (p.Calendar.IsWorking(d) && (p.Absences.Any(a => a.ResourceId == resourceId && a.Covers(d)) || (p.Resources.FirstOrDefault(r => r.Id == resourceId) is { } who && !p.IsWorkingFor(who, d)))) n++;
        return n;
    }

    public static List<Alert> Analyze(ProjectPlan p)
    {
        var list = new List<Alert>();
        var evm = Economics.Compute(p);
        var today = p.Today;
        var leaves = p.Tasks.Where(t => !t.IsSummary).ToList();

        // schedule
        foreach (var t in leaves.Where(t => !t.IsComplete && t.DurationDays > 0 && t.Finish.Date < today).OrderBy(t => t.Finish))
            list.Add(new Alert(AlertLevel.Critical, "late", t.Name, p.Calendar.WorkingDaysBetween(t.Finish.AddDays(1), today)));
        foreach (var t in leaves.Where(t => !t.IsComplete && t.Deadline is { } dl && t.Finish.Date > dl.Date))
            list.Add(new Alert(AlertLevel.Critical, "deadline", t.Name, p.Calendar.WorkingDaysBetween(t.Deadline!.Value.AddDays(1), t.Finish)));
        if (evm.Pv > 0 && evm.Spi < 0.75) list.Add(new Alert(AlertLevel.Critical, "spi", evm.Spi.ToString("0.00")));
        else if (evm.Pv > 0 && evm.Spi < 0.9) list.Add(new Alert(AlertLevel.Warning, "spi", evm.Spi.ToString("0.00")));

        // money
        if (p.Budget <= 0) list.Add(new Alert(AlertLevel.Info, "noBudget"));
        else
        {
            if (evm.Eac > p.Budget) list.Add(new Alert(AlertLevel.Critical, "overBudget", p.Money(evm.Eac - p.Budget)));
            else if (evm.Eac > p.Budget * 0.9) list.Add(new Alert(AlertLevel.Warning, "nearBudget", p.Money(p.Budget - evm.Eac)));
            if (evm.Bac > p.Budget) list.Add(new Alert(AlertLevel.Critical, "planOverBudget", p.Money(evm.Bac - p.Budget)));
        }
        if (evm.Ac > 0 && evm.Cpi < 0.75) list.Add(new Alert(AlertLevel.Critical, "cpi", evm.Cpi.ToString("0.00")));
        else if (evm.Ac > 0 && evm.Cpi < 0.9) list.Add(new Alert(AlertLevel.Warning, "cpi", evm.Cpi.ToString("0.00")));

        // margin
        if (p.Revenue > 0)
        {
            if (evm.ForecastMargin < 0) list.Add(new Alert(AlertLevel.Critical, "loss", p.Money(-evm.ForecastMargin)));
            else if (evm.ForecastMarginPct < p.TargetMarginPct) list.Add(new Alert(AlertLevel.Warning, "lowMargin", evm.ForecastMarginPct.ToString("0.#"), p.TargetMarginPct.ToString("0.#")));
        }
        else list.Add(new Alert(AlertLevel.Info, "noRevenue"));

        // FinOps: cloud and AI
        foreach (var cat in new[] { CostCategory.Cloud, CostCategory.Ai })
        {
            var f = Economics.FinOps(p, cat);
            if (f.Items == 0) continue;
            var key = cat == CostCategory.Cloud ? "cloud" : "ai";
            if (f.OverCap) list.Add(new Alert(AlertLevel.Critical, key + "OverCap", p.Money(f.Forecast - f.Cap)));
            else if (f.Forecast > f.Planned * 1.1 && f.Planned > 0) list.Add(new Alert(AlertLevel.Warning, key + "Drift", p.Money(f.Forecast - f.Planned)));
        }
        if (p.CostItems.Any(i => i.Category == CostCategory.Ai) && (p.AiOwnerId == null || p.Resources.All(r => r.Id != p.AiOwnerId)))
            list.Add(new Alert(AlertLevel.Warning, "aiNoOwner"));
        else
            foreach (var i in p.CostItems.Where(i => i.Category == CostCategory.Ai && i.OwnerId == null))
                list.Add(new Alert(AlertLevel.Info, "aiItemNoOwner", i.Name));

        // team
        var over = Overloads(p);
        foreach (var (id, o) in over)
            if (p.Resources.FirstOrDefault(r => r.Id == id) is { } r) list.Add(new Alert(AlertLevel.Warning, "overload", r.Name, o.Days, o.Peak.ToString("0.#")));
        foreach (var t in leaves.Where(t => !t.IsComplete))
            foreach (var a in t.Assignments)
                if (AbsentDays(p, a.ResourceId, t.Start, t.Finish) is > 0 and var days && p.Resources.FirstOrDefault(r => r.Id == a.ResourceId) is { } r)
                    list.Add(new Alert(AlertLevel.Warning, "absent", r.Name, t.Name, days));
        var unassigned = leaves.Count(t => t.DurationDays > 0 && !t.IsComplete && t.Assignments.Count == 0);
        if (unassigned > 0) list.Add(new Alert(AlertLevel.Info, "unassigned", unassigned));
        foreach (var m in p.Meetings.Where(m => m.Start.Date >= today))
            foreach (var id in m.Attendees)
                if (p.Absences.Any(a => a.ResourceId == id && a.Covers(m.Start)) && p.Resources.FirstOrDefault(r => r.Id == id) is { } r)
                    list.Add(new Alert(AlertLevel.Warning, "meetingAbsent", r.Name, m.Title, m.Start.ToString("d")));

        // risks
        foreach (var r in p.Risks.Where(r => r.Status == RiskStatus.Open && r.Score >= 15))
            list.Add(new Alert(AlertLevel.Warning, "risk", r.Title, r.Score));

        // documentation
        foreach (var r in p.Runbooks.Where(r => r.NextReview is { } n && n.Date < today))
            list.Add(new Alert(AlertLevel.Warning, "runbookStale", r.Title, (today - r.NextReview!.Value.Date).Days));
        foreach (var r in p.Runbooks.Where(r => r.LastReviewed == null && r.Severity >= RunbookSeverity.High))
            list.Add(new Alert(AlertLevel.Info, "runbookNeverReviewed", r.Title));
        var proposed = p.Adrs.Count(a => a.Status == AdrStatus.Proposed && (today - a.Date.Date).Days > 14);
        if (proposed > 0) list.Add(new Alert(AlertLevel.Info, "adrPending", proposed));
        var untraced = p.Specs.Where(s => s.Status is SpecStatus.Approved or SpecStatus.Implemented).Sum(s => s.Requirements.Count(r => r.Priority == Priority.Must && r.TaskId == null && !r.Done));
        if (untraced > 0) list.Add(new Alert(AlertLevel.Warning, "specUntraced", untraced));

        // advice: more people or more money
        var behind = list.Any(a => a.Code is "late" or "deadline" or "spi") || over.Count > 0;
        if (behind)
        {
            var roleIds = over.Keys.Select(id => p.Resources.FirstOrDefault(r => r.Id == id)?.RoleId).Where(x => x != null).Distinct().ToList();
            var roles = string.Join(", ", roleIds.Select(id => p.Roles.FirstOrDefault(r => r.Id == id)?.Name).Where(n => n != null));
            list.Add(new Alert(AlertLevel.Warning, "addPeople", roles.Length > 0 ? roles : "-"));
        }
        if (p.Budget > 0 && evm.Eac > p.Budget) list.Add(new Alert(AlertLevel.Warning, "needFunds", p.Money(evm.Eac - p.Budget)));
        return list.OrderByDescending(a => a.Level).ToList();
    }
}
