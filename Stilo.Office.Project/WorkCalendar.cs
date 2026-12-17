namespace Stilo.Office.Project;

/// <summary>Working days of a project: which weekdays are worked and which dates are holidays.</summary>
public sealed class WorkCalendar
{
    private const int MaxScan = 100_000;

    public HashSet<DayOfWeek> WorkingDays { get; } = new() { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
    public HashSet<DateTime> Holidays { get; } = new();
    /// <summary>Names of the holidays (when they come from a national calendar or were typed in).</summary>
    public Dictionary<DateTime, string> HolidayNames { get; } = new();
    /// <summary>Country whose public holidays were loaded (ISO code), if any.</summary>
    public string? Country { get; set; }
    /// <summary>Region (Land, comunidad, canton, city, nation of the UK, state) whose holidays were added, when the country has regional ones.</summary>
    public string? Region { get; set; }
    public double HoursPerDay { get; set; } = 8;

    public bool IsWorking(DateTime d) => WorkingDays.Contains(d.DayOfWeek) && !Holidays.Contains(d.Date);

    private void Check()
    {
        if (WorkingDays.Count == 0) throw new InvalidOperationException("The calendar has no working weekday.");
    }

    public DateTime FirstWorkingOnOrAfter(DateTime d)
    {
        Check();
        d = d.Date;
        for (var i = 0; i < MaxScan; i++, d = d.AddDays(1))
            if (IsWorking(d)) return d;
        throw new InvalidOperationException("No working day found: the calendar is almost all holidays.");
    }

    /// <summary>The date that is <paramref name="n"/> working days after <paramref name="start"/> (start is moved to a working day first).</summary>
    public DateTime AddWorkingDays(DateTime start, int n)
    {
        var d = FirstWorkingOnOrAfter(start);
        for (var left = n; left > 0; left--)
            d = FirstWorkingOnOrAfter(d.AddDays(1));
        return d;
    }

    /// <summary>Number of working days in [from, to).</summary>
    public int WorkingDaysBetween(DateTime from, DateTime to)
    {
        Check();
        var n = 0;
        for (var d = from.Date; d < to.Date; d = d.AddDays(1))
            if (IsWorking(d)) n++;
        return n;
    }
}
