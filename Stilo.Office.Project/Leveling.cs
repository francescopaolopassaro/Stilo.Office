namespace Stilo.Office.Project;

public sealed record LevelingResult(int DelayedTasks, double AddedDays, int RemainingOverloads, DateTime OldFinish, DateTime NewFinish, int SplitTasks = 0);

/// <summary>
/// Resource levelling: until nobody is booked above their capacity it either splits a task that is already under way (it pauses on the clashing
/// day and goes on afterwards, see <see cref="ProjectTask.Pauses"/>) or postpones one that has not started, one working day at a time.
/// Tasks with slack go first (the project end does not move); critical tasks are delayed only when nothing else helps.
/// The delay is kept in <see cref="ProjectTask.LevelDelayDays"/>, so it can be cleared and the plan goes back as it was.
/// </summary>
public static class Leveling
{
    public static void Clear(ProjectPlan p) { foreach (var t in p.Tasks) { t.LevelDelayDays = 0; t.Pauses.Clear(); } p.Schedule(); }

    public static LevelingResult Run(ProjectPlan p, int maxSteps = 5000)
    {
        foreach (var t in p.Tasks) { t.LevelDelayDays = 0; t.Pauses.Clear(); }
        p.Schedule();
        var oldFinish = p.Tasks.Count > 0 ? p.Tasks.Max(t => t.Finish) : p.Start;
        var stuck = new HashSet<(int Res, DateTime Day)>();
        for (var step = 0; step < maxSteps; step++)
        {
            var hit = FirstOverload(p, stuck);
            if (hit == null) break;
            var (res, day, tasks) = hit.Value;
            // a task whose start is pinned (manual, must start/finish on) cannot give way: move the others when there are others
            var movable = tasks.Where(t => !Pinned(t)).ToList();
            if (movable.Count > 0) tasks = movable;
            // candidates start on or before the day; delaying one that starts on the day itself moves it out of the clash
            var pick = tasks.OrderBy(t => t.IsCritical ? 1 : 0).ThenByDescending(t => t.SlackDays).ThenByDescending(t => t.Start).ThenByDescending(t => t.Id).First();
            if (pick.Start.Date < day.Date && tasks.Any(t => t.Start.Date == day.Date)) pick = tasks.Where(t => t.Start.Date == day.Date).OrderBy(t => t.IsCritical ? 1 : 0).ThenByDescending(t => t.SlackDays).First();
            // already under way on that day: split it (pause the day), otherwise it simply starts one day later
            var offset = pick.Start.Date < day.Date ? p.Calendar.WorkingDaysBetween(pick.Start.Date, day.Date) : 0;
            if (offset > 0 && !pick.Pauses.Contains(offset) && pick.Pauses.Count < 200)
            {
                pick.Pauses.Add(offset);
                p.Schedule();
                continue;
            }
            pick.LevelDelayDays += 1;
            p.Schedule();
            if (pick.LevelDelayDays > 400) { pick.LevelDelayDays -= 1; stuck.Add((res, day)); p.Schedule(); }
        }
        var left = Health.Overloads(p).Values.Sum(o => o.Days);
        var delayed = p.Tasks.Where(t => t.LevelDelayDays > 0).ToList();
        var split = p.Tasks.Count(t => t.Pauses.Count > 0);
        var newFinish = p.Tasks.Count > 0 ? p.Tasks.Max(t => t.Finish) : p.Start;
        return new LevelingResult(delayed.Count, delayed.Sum(t => t.LevelDelayDays), left, oldFinish, newFinish, split);
    }

    private static bool Pinned(ProjectTask t) => t.IsManual || (t.ConstraintDate != null && t.Constraint is ConstraintType.MustStartOn or ConstraintType.MustFinishOn);

    private static (int Res, DateTime Day, List<ProjectTask> Tasks)? FirstOverload(ProjectPlan p, HashSet<(int, DateTime)> skip)
    {
        var open = p.Tasks.Where(t => !t.IsSummary && t.DurationDays > 0 && !t.IsComplete && t.Assignments.Count > 0).ToList();
        var days = open.SelectMany(t => Enumerable.Range(0, (t.Finish.Date - t.Start.Date).Days + 1).Select(i => t.Start.Date.AddDays(i)).Where(t.IsActiveOn)).Where(p.Calendar.IsWorking).Distinct().OrderBy(d => d);
        foreach (var d in days)
            foreach (var r in p.Resources)
            {
                if (skip.Contains((r.Id, d))) continue;
                if (!p.IsWorkingFor(r, d)) continue;
                var here = open.Where(t => t.IsActiveOn(d) && t.Assignments.Any(a => a.ResourceId == r.Id)).ToList();
                var load = here.Sum(t => t.Assignments.First(a => a.ResourceId == r.Id).Units);
                if (load > r.MaxUnits + 1e-9 && here.Count > 1) return (r.Id, d, here);
            }
        return null;
    }
}
