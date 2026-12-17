namespace Stilo.Office.Project;

/// <summary>Critical-path scheduling over working-day indexes (forward pass, backward pass, slack).</summary>
internal static class Scheduler
{
    private const double Eps = 1e-9;

    public static ScheduleResult Run(ProjectPlan plan)
    {
        var res = new ScheduleResult();
        var tasks = plan.Tasks;
        if (tasks.Count == 0) { res.Start = res.Finish = plan.Calendar.FirstWorkingOnOrAfter(plan.Start); return res; }

        var ids = new Dictionary<int, ProjectTask>();
        foreach (var t in tasks)
            if (!ids.TryAdd(t.Id, t)) res.Errors.Add($"Duplicate task id {t.Id}.");
        if (!res.Success) return res;

        Outline(tasks);

        foreach (var t in tasks.Where(x => x.Type == TaskType.FixedWork && x.FixedWorkHours is > 0 && x.Assignments.Count == 0 && !x.IsSummary))
            res.Warnings.Add($"Task {t.Id} has fixed work but nobody assigned.");
        foreach (var t in tasks)
            if (t.Type == TaskType.FixedWork && t.FixedWorkHours is > 0 && t.Assignments.Count > 0 && !t.IsSummary)
                t.DurationDays = Math.Round(t.FixedWorkHours.Value / (plan.Calendar.HoursPerDay * Math.Max(0.01, t.Assignments.Sum(a => a.Units))), 2);

        var anchor = plan.Calendar.FirstWorkingOnOrAfter(plan.Start);
        double IndexOf(DateTime d) => Math.Max(0, plan.Calendar.WorkingDaysBetween(anchor, plan.Calendar.FirstWorkingOnOrAfter(d)));

        // edges: predecessor -> successor (leaf successors only) and child -> summary
        var preds = tasks.ToDictionary(t => t.Id, _ => new List<(ProjectTask Pred, Dependency Dep)>());
        var succs = tasks.ToDictionary(t => t.Id, _ => new List<(ProjectTask Succ, Dependency Dep)>());
        var indeg = tasks.ToDictionary(t => t.Id, _ => 0);
        void Edge(ProjectTask from, ProjectTask to) { indeg[to.Id]++; succs[from.Id].Add((to, new Dependency(from.Id))); }
        foreach (var t in tasks)
        {
            foreach (var d in t.Predecessors)
            {
                if (!ids.TryGetValue(d.TaskId, out var p)) { res.Errors.Add($"Task {t.Id}: predecessor {d.TaskId} does not exist."); continue; }
                if (p.Id == t.Id) { res.Errors.Add($"Task {t.Id} cannot depend on itself."); continue; }
                if (t.IsSummary) { res.Warnings.Add($"Task {t.Id} is a summary: its predecessor {d.TaskId} is ignored."); continue; }
                preds[t.Id].Add((p, d));
                indeg[t.Id]++;
                succs[p.Id].Add((t, d));
            }
            if (t.ParentId is { } pid) Edge(t, ids[pid]);
        }
        if (!res.Success) return res;

        // Kahn topological order (also detects cycles)
        var order = new List<ProjectTask>(tasks.Count);
        var queue = new Queue<ProjectTask>(tasks.Where(t => indeg[t.Id] == 0));
        var left = new Dictionary<int, int>(indeg);
        while (queue.Count > 0)
        {
            var t = queue.Dequeue();
            order.Add(t);
            foreach (var (s, _) in succs[t.Id])
                if (--left[s.Id] == 0) queue.Enqueue(s);
        }
        if (order.Count < tasks.Count)
        {
            res.Errors.Add("Circular dependency between tasks: " + string.Join(", ", tasks.Where(t => left[t.Id] > 0).Select(t => t.Id)) + ".");
            return res;
        }

        var children = tasks.Where(t => t.ParentId != null).GroupBy(t => t.ParentId!.Value).ToDictionary(g => g.Key, g => g.ToList());

        var eff0 = new Dictionary<int, double>();
        // forward pass
        foreach (var t in order)
        {
            if (t.IsSummary)
            {
                var ch = children[t.Id];
                t.Es = ch.Min(c => c.Es);
                t.Ef = ch.Max(c => c.Ef);
                continue;
            }
            // the duration depends on where the task starts (the people's own calendars), and the start on the duration
            // (finish-to-finish links, finish constraints): two rounds settle it
            var d = Math.Max(0, t.DurationDays);
            var s = 0.0;
            List<DateTime> paused = new();
            for (var round = 0; round < 3; round++)
            {
                s = 0.0;
                foreach (var (p, dep) in preds[t.Id])
                {
                    var need = dep.Type switch
                    {
                        DependencyType.FinishToStart => p.Ef + dep.LagDays,
                        DependencyType.StartToStart => p.Es + dep.LagDays,
                        DependencyType.FinishToFinish => p.Ef + dep.LagDays - d,
                        _ => p.Es + dep.LagDays - d,
                    };
                    s = Math.Max(s, need);
                }
                if (t.IsManual && t.ConstraintDate is { } md0) s = IndexOf(md0);
                else s += Math.Max(0, t.LevelDelayDays);
                if (t.ConstraintDate is { } cd)
                {
                    switch (t.Constraint)
                    {
                        case ConstraintType.StartNoEarlierThan: s = Math.Max(s, IndexOf(cd)); break;
                        case ConstraintType.MustStartOn: s = IndexOf(cd); break;
                        case ConstraintType.FinishNoEarlierThan: s = Math.Max(s, IndexOf(cd) + 1 - d); break;
                        case ConstraintType.MustFinishOn: s = Math.Max(0, IndexOf(cd) + 1 - d); break;
                    }
                }
                var (eff, pd) = EffectiveDuration(plan, t, anchor, s);
                paused = pd;
                if (Math.Abs(eff - d) < Eps) break;
                d = eff;
            }
            t.Es = s;
            t.Ef = s + d;
            eff0[t.Id] = d;
            t.PausedDates = paused;
        }

        var end = tasks.Max(t => t.Ef);

        // backward pass
        foreach (var t in Enumerable.Reverse(order))
        {
            if (t.IsSummary) continue;
            var d = eff0.TryGetValue(t.Id, out var de) ? de : Math.Max(0, t.DurationDays);
            var lf = end;
            foreach (var (s, dep) in succs[t.Id])
            {
                if (s.IsSummary) continue;
                var cand = dep.Type switch
                {
                    DependencyType.FinishToStart => s.Ls - dep.LagDays,
                    DependencyType.StartToStart => s.Ls - dep.LagDays + d,
                    DependencyType.FinishToFinish => s.Lf - dep.LagDays,
                    _ => s.Lf - dep.LagDays + d,
                };
                lf = Math.Min(lf, cand);
            }
            if (t.ConstraintDate is { } kd)
                switch (t.Constraint)
                {
                    case ConstraintType.FinishNoLaterThan: case ConstraintType.MustFinishOn: lf = Math.Min(lf, IndexOf(kd) + 1); break;
                    case ConstraintType.StartNoLaterThan: case ConstraintType.MustStartOn: lf = Math.Min(lf, IndexOf(kd) + d); break;
                }
            t.Lf = lf;
            t.Ls = lf - d;
        }

        // slack, criticality, dates (children before parents: iterate from the end)
        foreach (var t in tasks.Where(t => !t.IsSummary))
        {
            t.SlackDays = Math.Max(0, Math.Round(t.Ls - t.Es, 6));
            t.IsCritical = t.SlackDays <= Math.Max(Eps, plan.CriticalSlackDays);
        }
        foreach (var t in tasks) t.SpanDays = t.IsSummary ? t.Ef - t.Es : Math.Max(0, t.DurationDays);
        for (var i = tasks.Count - 1; i >= 0; i--)
        {
            var t = tasks[i];
            if (!t.IsSummary) continue;
            var ch = children[t.Id];
            t.SlackDays = ch.Min(c => c.SlackDays);
            t.IsCritical = ch.Any(c => c.IsCritical);
            var totalDur = ch.Sum(c => c.SpanDays);
            t.PercentComplete = totalDur > 0
                ? ch.Sum(c => c.SpanDays * c.PercentComplete) / totalDur
                : ch.Average(c => c.PercentComplete);
        }
        foreach (var t in tasks)
        {
            t.Start = DateAt(plan, anchor, Math.Floor(t.Es + Eps));
            var lastIdx = t.Ef - t.Es <= Eps ? Math.Floor(t.Es + Eps) : Math.Ceiling(t.Ef - Eps) - 1;
            t.Finish = DateAt(plan, anchor, Math.Max(lastIdx, Math.Floor(t.Es + Eps)));
            if (t.ConstraintDate is { } kd && !t.IsSummary
                && ((t.Constraint == ConstraintType.StartNoLaterThan && t.Start > kd.Date) || (t.Constraint == ConstraintType.FinishNoLaterThan && t.Finish > kd.Date)))
                res.Warnings.Add($"Task {t.Id} breaks its constraint.");
            if (t.Deadline is { } dl && t.Finish > dl.Date) res.Warnings.Add($"Task {t.Id} finishes after its deadline.");
        }

        res.Start = tasks.Min(t => t.Start);
        res.Finish = tasks.Max(t => t.Finish);
        res.CriticalPath = tasks.Where(t => !t.IsSummary && t.IsCritical).OrderBy(t => t.Es).Select(t => t.Id).ToList();
        return res;
    }

    /// <summary>
    /// Length in project working days of a task that starts at <paramref name="startIndex"/>. The work advances on the days when at least one of
    /// the people assigned is at work (own weekdays, own country and region holidays) and the task is not paused (split task); the other days
    /// are skipped. Without assignees with their own calendar and without pauses it is simply the duration.
    /// </summary>
    internal static (double Days, List<DateTime> Paused) EffectiveDuration(ProjectPlan plan, ProjectTask t, DateTime anchor, double startIndex)
    {
        var d = Math.Max(0, t.DurationDays);
        var paused = new List<DateTime>();
        if (d <= 0 || t.IsSummary) return (d, paused);
        var people = t.Assignments.Select(a => plan.Resources.FirstOrDefault(r => r.Id == a.ResourceId)).Where(r => r != null).Cast<ProjectResource>().ToList();
        var own = people.Count > 0 && people.All(r => r.WorkingDays != null || r.HolidayCountry != null);
        // someone on the project calendar keeps the task moving every project day; only when everybody has an own calendar can it stall
        if (!own && t.Pauses.Count == 0) return (d, paused);
        var day = plan.Calendar.AddWorkingDays(anchor, (int)Math.Floor(startIndex + Eps));
        var remaining = d; var k = 0; double span = 0;
        while (remaining > Eps && k < 4000)
        {
            var isPause = k > 0 && t.Pauses.Contains(k);
            var available = !isPause && (!own || people.Any(r => plan.IsWorkingFor(r, day)));
            if (isPause) paused.Add(day.Date);
            if (available) { var used = Math.Min(1, remaining); remaining -= used; span = k + used; }
            k++;
            day = plan.Calendar.AddWorkingDays(day, 1);
        }
        return (span <= 0 ? d : span, paused);
    }

    private static DateTime DateAt(ProjectPlan plan, DateTime anchor, double index) => plan.Calendar.AddWorkingDays(anchor, (int)index);

    /// <summary>Sets parent, summary flag and WBS code from the outline levels (levels are clamped so none skips a depth).</summary>
    private static void Outline(List<ProjectTask> tasks)
    {
        var counters = new List<int>();
        var stack = new Stack<ProjectTask>();
        ProjectTask? prev = null;
        foreach (var t in tasks)
        {
            var max = prev == null ? 1 : prev.OutlineLevel + 1;
            t.OutlineLevel = Math.Clamp(t.OutlineLevel, 1, max);
            t.IsSummary = false;
            t.ParentId = null;
            while (stack.Count > 0 && stack.Peek().OutlineLevel >= t.OutlineLevel) stack.Pop();
            if (stack.Count > 0) { t.ParentId = stack.Peek().Id; stack.Peek().IsSummary = true; }
            while (counters.Count < t.OutlineLevel) counters.Add(0);
            if (counters.Count > t.OutlineLevel) counters.RemoveRange(t.OutlineLevel, counters.Count - t.OutlineLevel);
            counters[t.OutlineLevel - 1]++;
            t.Wbs = string.Join('.', counters);
            stack.Push(t);
            prev = t;
        }
    }
}
