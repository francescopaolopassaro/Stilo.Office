namespace Stilo.Office.Project;

/// <summary>One row of the monthly timesheet: a person on a task, with the hours of every day of the month.</summary>
public sealed record TsLine(ProjectResource Resource, ProjectTask Task, double[] Planned, double[] Actual, double Rate)
{
    public double PlannedTotal => Planned.Sum();
    public double ActualTotal => Actual.Sum();
    public double Variance => ActualTotal - PlannedTotal;
    public double Cost => ActualTotal * Rate;
}

/// <summary>The consuntivo of a month: every line plus the totals per day.</summary>
public sealed class TsReport
{
    public int Year { get; init; }
    public int Month { get; init; }
    public int Days { get; init; }
    public List<TsLine> Lines { get; init; } = new();
    public string ProjectName { get; init; } = "";
    public string Currency { get; init; } = "EUR";
    public double HoursPerDay { get; init; } = 8;
    public DateTime Day(int i) => new DateTime(Year, Month, 1).AddDays(i);
    public double[] DayTotals(int? resourceId = null)
    {
        var t = new double[Days];
        foreach (var l in Lines.Where(l => resourceId == null || l.Resource.Id == resourceId))
            for (var i = 0; i < Days; i++) t[i] += l.Actual[i];
        return t;
    }
    public double PlannedTotal => Lines.Sum(l => l.PlannedTotal);
    public double ActualTotal => Lines.Sum(l => l.ActualTotal);
    public double Cost => Lines.Sum(l => l.Cost);
}

public static class Timesheet
{
    public static double Get(ProjectPlan p, int resourceId, int taskId, DateTime d) =>
        p.TimeEntries.FirstOrDefault(e => e.ResourceId == resourceId && e.TaskId == taskId && e.Date.Date == d.Date)?.Hours ?? 0;

    /// <summary>Sets the hours of a day; zero removes the entry.</summary>
    public static void Set(ProjectPlan p, int resourceId, int taskId, DateTime d, double hours)
    {
        hours = Math.Round(Math.Clamp(hours, 0, 24), 2);
        var e = p.TimeEntries.FirstOrDefault(x => x.ResourceId == resourceId && x.TaskId == taskId && x.Date.Date == d.Date);
        if (hours <= 0) { if (e != null) p.TimeEntries.Remove(e); return; }
        if (e == null) p.TimeEntries.Add(new TimeEntry { ResourceId = resourceId, TaskId = taskId, Date = d.Date, Hours = hours });
        else e.Hours = hours;
    }

    /// <summary>Hours the plan expects from the person on that task on that day (nothing on days off, holidays or absences).</summary>
    public static double PlannedOn(ProjectPlan p, ProjectResource r, ProjectTask t, DateTime d)
    {
        if (t.DurationDays <= 0 || !t.IsActiveOn(d) || !p.Calendar.IsWorking(d)) return 0;
        if (p.Absences.Any(a => a.ResourceId == r.Id && a.Covers(d)) || !p.IsWorkingFor(r, d)) return 0;
        var units = t.Assignments.FirstOrDefault(a => a.ResourceId == r.Id)?.Units ?? 0;
        return p.Calendar.HoursPerDay * units;
    }

    /// <summary>Tasks a person works on: those assigned to them (not summaries) and those they already booked hours on.</summary>
    public static List<ProjectTask> TasksOf(ProjectPlan p, int resourceId) =>
        p.Tasks.Where(t => !t.IsSummary && t.DurationDays > 0 && (t.Assignments.Any(a => a.ResourceId == resourceId) || p.TimeEntries.Any(e => e.ResourceId == resourceId && e.TaskId == t.Id))).ToList();

    public static double ActualHours(ProjectPlan p, int taskId) => p.TimeEntries.Where(e => e.TaskId == taskId).Sum(e => e.Hours);

    /// <summary>Real labour cost of a task from the hours booked; null when nobody booked hours on it.</summary>
    public static double? ActualLabourCost(ProjectPlan p, ProjectTask t)
    {
        var entries = p.TimeEntries.Where(e => e.TaskId == t.Id).ToList();
        if (entries.Count == 0) return null;
        return entries.Sum(e => e.Hours * (p.Resources.FirstOrDefault(r => r.Id == e.ResourceId) is { } r ? p.RateOf(r) : 0));
    }

    /// <summary>The report of a month for one person, or for the whole team when no person is given.</summary>
    public static TsReport Build(ProjectPlan p, int year, int month, int? resourceId = null)
    {
        p.Schedule();
        var days = DateTime.DaysInMonth(year, month);
        var report = new TsReport { Year = year, Month = month, Days = days, ProjectName = p.Name, Currency = p.Currency, HoursPerDay = p.Calendar.HoursPerDay };
        foreach (var r in p.Resources.Where(r => resourceId == null || r.Id == resourceId))
            foreach (var t in TasksOf(p, r.Id))
            {
                var planned = new double[days]; var actual = new double[days];
                for (var i = 0; i < days; i++)
                {
                    var d = new DateTime(year, month, i + 1);
                    planned[i] = PlannedOn(p, r, t, d);
                    actual[i] = Get(p, r.Id, t.Id, d);
                }
                if (planned.Sum() > 0 || actual.Sum() > 0) report.Lines.Add(new TsLine(r, t, planned, actual, p.RateOf(r)));
            }
        return report;
    }
}
