namespace Stilo.Office.Project;

/// <summary>Earned value indicators at the status date.</summary>
public sealed record Evm(DateTime Date, double Bac, double Budget, double Pv, double Ev, double Ac, double Cpi, double Spi, double Eac, double Etc, double Vac, double Revenue = 0, double PlannedMargin = 0, double ForecastMargin = 0, double ForecastMarginPct = 0)
{
    /// <summary>Money available: the approved budget, or the plan itself when no budget was set.</summary>
    public double Limit => Budget > 0 ? Budget : Bac;
}

public sealed record SPoint(DateTime Date, double Pv);

public static class Economics
{
    private static double Fraction(ProjectPlan p, ProjectTask t, DateTime d)
    {
        if (t.DurationDays <= 0) return d.Date >= t.Start.Date ? 1 : 0;
        if (d.Date < t.Start.Date) return 0;
        if (d.Date >= t.Finish.Date) return 1;
        int Count(DateTime to) { var n = 0; for (var x = t.Start.Date; x <= to.Date; x = x.AddDays(1)) if (p.Calendar.IsWorking(x)) n++; return n; }
        return Math.Min(1.0, Count(d) / (double)Math.Max(1, Count(t.Finish)));
    }

    private static IEnumerable<ProjectTask> Leaves(ProjectPlan p) => p.Tasks.Where(t => !t.IsSummary);

    public static double LabourCost(ProjectPlan p) => Leaves(p).Sum(p.Cost);
    public static double ItemsCost(ProjectPlan p) => p.CostItems.Sum(i => i.Total);

    /// <summary>Planned value of everything (work and fixed costs) at a date.</summary>
    public static double PlannedAt(ProjectPlan p, DateTime d) =>
        Leaves(p).Sum(t => p.Cost(t) * Fraction(p, t, d)) + p.CostItems.Sum(i => i.Dates().Count(x => x <= d.Date) * i.Amount);

    public static Evm Compute(ProjectPlan p)
    {
        var today = p.Today;
        var bac = LabourCost(p) + ItemsCost(p);
        var pv = PlannedAt(p, today);
        var items = p.CostItems.Sum(i => i.Dates().Count(x => x <= today) * i.Amount);
        var itemsActual = p.CostItems.Sum(i => i.ActualToDate ?? i.Dates().Count(x => x <= today) * i.Amount);
        var ev = Leaves(p).Sum(t => p.Cost(t) * t.PercentComplete / 100.0) + items;
        var ac = Leaves(p).Sum(t => t.ActualCost ?? Timesheet.ActualLabourCost(p, t) ?? p.Cost(t) * t.PercentComplete / 100.0) + itemsActual;
        var cpi = ac > 0 ? ev / ac : 1;
        var spi = pv > 0 ? ev / pv : 1;
        var eac = cpi > 0 ? ac + (bac - ev) / cpi : bac;
        var fm = p.Revenue > 0 ? p.Revenue - eac : 0;
        return new Evm(today, bac, p.Budget, pv, ev, ac, cpi, spi, eac, eac - ac, (p.Budget > 0 ? p.Budget : bac) - eac,
            p.Revenue, p.Revenue > 0 ? p.Revenue - bac : 0, fm, p.Revenue > 0 ? fm / p.Revenue * 100 : 0);
    }

    /// <summary>Cumulative planned cost over time (the S-curve), one point per week.</summary>
    public static List<SPoint> SCurve(ProjectPlan p)
    {
        var list = new List<SPoint>();
        if (p.Tasks.Count == 0) return list;
        var from = p.Tasks.Min(t => t.Start).Date;
        var to = p.Tasks.Max(t => t.Finish).Date;
        for (var d = from; d < to; d = d.AddDays(7)) list.Add(new SPoint(d, PlannedAt(p, d)));
        list.Add(new SPoint(to, PlannedAt(p, to)));
        return list;
    }

    /// <summary>Spending on one FinOps area (cloud or AI): plan, real spending, projection to the end and the cap.</summary>
    public sealed record FinOpsLine(CostCategory Category, double Planned, double Actual, double Forecast, double Cap, int Items, int WithoutOwner)
    {
        public bool OverCap => Cap > 0 && Forecast > Cap;
        public double ShareOfCost { get; init; }
    }

    /// <summary>Spending of a FinOps area split by provider (items without a provider are grouped under an empty name).</summary>
    public static List<(string Provider, double Planned, double Actual, double Forecast)> ByProvider(ProjectPlan p, CostCategory cat) =>
        p.CostItems.Where(i => i.Category == cat)
            .GroupBy(i => (i.Provider ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => (g.Key, g.Sum(i => i.Total), g.Sum(i => i.ActualToDate ?? i.Dates().Count(x => x <= p.Today) * i.Amount), g.Sum(i => ForecastOf(p, i))))
            .OrderByDescending(x => x.Item4).ToList();

    /// <summary>The projection of a usage-based cost: the pace so far, carried to all its occurrences.</summary>
    public static double ForecastOf(ProjectPlan p, CostItem i)
    {
        if (i.ActualToDate is not { } a) return i.Total;
        if (!i.Monthly) return Math.Max(a, i.Total);
        var elapsed = Math.Max(1, i.Dates().Count(x => x <= p.Today));
        return a / elapsed * i.Occurrences;
    }

    public static FinOpsLine FinOps(ProjectPlan p, CostCategory cat)
    {
        var items = p.CostItems.Where(i => i.Category == cat).ToList();
        var planned = items.Sum(i => i.Total);
        var actual = items.Sum(i => i.ActualToDate ?? i.Dates().Count(x => x <= p.Today) * i.Amount);
        var total = LabourCost(p) + ItemsCost(p);
        var forecast = items.Sum(i => ForecastOf(p, i));
        return new FinOpsLine(cat, planned, actual, forecast, cat == CostCategory.Cloud ? p.CloudBudget : p.AiBudget, items.Count, items.Count(i => i.OwnerId == null))
        { ShareOfCost = total > 0 ? planned / total * 100 : 0 };
    }

    /// <summary>Planned cost by category; labour comes first.</summary>
    public static List<(string Key, double Value)> ByCategory(ProjectPlan p)
    {
        var list = new List<(string, double)> { ("labour", LabourCost(p)) };
        foreach (CostCategory c in Enum.GetValues<CostCategory>())
            list.Add((c.ToString().ToLowerInvariant(), p.CostItems.Where(i => i.Category == c).Sum(i => i.Total)));
        return list;
    }

    /// <summary>Planned cost per month: labour spread over each task's working days, plus the fixed costs.</summary>
    public static List<(DateTime Month, double Value)> ByMonth(ProjectPlan p)
    {
        var map = new SortedDictionary<DateTime, double>();
        void Add(DateTime d, double v) { var k = new DateTime(d.Year, d.Month, 1); map[k] = map.GetValueOrDefault(k) + v; }
        foreach (var t in Leaves(p))
        {
            var cost = p.Cost(t);
            if (cost <= 0) continue;
            var days = new List<DateTime>();
            for (var d = t.Start.Date; d <= t.Finish.Date; d = d.AddDays(1)) if (p.Calendar.IsWorking(d) && t.IsActiveOn(d)) days.Add(d);
            if (days.Count == 0) Add(t.Start, cost); else foreach (var d in days) Add(d, cost / days.Count);
        }
        foreach (var i in p.CostItems) foreach (var d in i.Dates()) Add(d, i.Amount);
        return map.Select(kv => (kv.Key, kv.Value)).ToList();
    }
}
