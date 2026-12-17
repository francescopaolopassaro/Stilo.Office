namespace Stilo.Office.Project;

/// <summary>A project: tasks in outline order, resources and a working calendar.</summary>
public sealed class ProjectPlan
{
    public string Name { get; set; } = "Project";
    /// <summary>Kind chosen in the wizard (blank, software, marketing, event, sample).</summary>
    public string? Kind { get; set; }
    /// <summary>Overall progress 0-100, weighted by the length of the work tasks.</summary>
    public double Progress
    {
        get
        {
            var work = Tasks.Where(t => !t.IsSummary && t.DurationDays > 0).ToList();
            var total = work.Sum(t => t.DurationDays);
            return total <= 0 ? 0 : work.Sum(t => t.PercentComplete * t.DurationDays) / total;
        }
    }
    public DateTime Start { get; set; } = DateTime.Today;
    public WorkCalendar Calendar { get; } = new();
    public List<ProjectTask> Tasks { get; } = new();
    public List<ProjectResource> Resources { get; } = new();
    public List<ProjectRole> Roles { get; } = new();
    public List<CostItem> CostItems { get; } = new();
    public List<Absence> Absences { get; } = new();
    public List<Meeting> Meetings { get; } = new();
    public List<ProjectOffice> Offices { get; } = new();
    public List<ProjectRisk> Risks { get; } = new();
    /// <summary>Hours really worked, per person, task and day (the timesheet).</summary>
    public List<TimeEntry> TimeEntries { get; } = new();
    public List<Adr> Adrs { get; } = new();
    /// <summary>Connection data of the Azure DevOps project this plan is linked to (the access token is never stored in the file).</summary>
    public DevOpsLink? DevOps { get; set; }
    public List<CustomField> CustomFields { get; } = new();
    public List<SavedView> Views { get; } = new();
    /// <summary>A task counts as critical when its slack is at most this many working days (0 = classic critical path; 3-5 also shows near-critical paths).</summary>
    public double CriticalSlackDays { get; set; }
    public List<Runbook> Runbooks { get; } = new();
    public List<Specification> Specs { get; } = new();
    /// <summary>Currency code (see <see cref="Currencies"/>).</summary>
    public string Currency { get; set; } = "EUR";
    /// <summary>Approved budget; 0 means no budget set.</summary>
    public double Budget { get; set; }
    /// <summary>Date used for progress indicators; null means today.</summary>
    public DateTime? StatusDate { get; set; }
    /// <summary>Price agreed with the customer (what the project earns); 0 means not set.</summary>
    public double Revenue { get; set; }
    /// <summary>Margin the project should reach, in percent of the revenue.</summary>
    public double TargetMarginPct { get; set; } = 15;
    /// <summary>FinOps caps: maximum total spending on cloud and on AI (0 = none).</summary>
    public double CloudBudget { get; set; }
    public double AiBudget { get; set; }
    /// <summary>Person accountable for the use of AI in the project.</summary>
    public int? AiOwnerId { get; set; }
    public DateTime Today => (StatusDate ?? DateTime.Today).Date;

    public string Money(double v, int decimals = 0) => Currencies.Format(v, Currency, decimals);
    public static int NextId(IEnumerable<int> ids) => ids.DefaultIfEmpty(0).Max() + 1;

    public ProjectTask? Find(int id) => Tasks.FirstOrDefault(t => t.Id == id);

    public ProjectTask AddTask(string name, double durationDays = 1, int outlineLevel = 1)
    {
        var t = new ProjectTask { Id = Tasks.Count == 0 ? 1 : Tasks.Max(x => x.Id) + 1, Name = name, DurationDays = durationDays, OutlineLevel = Math.Max(1, outlineLevel) };
        Tasks.Add(t);
        return t;
    }

    public ProjectResource AddResource(string name, double rate = 0)
    {
        var r = new ProjectResource { Id = Resources.Count == 0 ? 1 : Resources.Max(x => x.Id) + 1, Name = name, Rate = rate };
        Resources.Add(r);
        return r;
    }

    public ProjectRole AddRole(string name, double rate = 0)
    {
        var r = new ProjectRole { Id = Roles.Count == 0 ? 1 : Roles.Max(x => x.Id) + 1, Name = name, Rate = rate };
        Roles.Add(r);
        return r;
    }

    public ProjectRole? RoleOf(ProjectResource r) => r.RoleId is { } id ? Roles.FirstOrDefault(x => x.Id == id) : null;

    /// <summary>Hourly rate actually used for a person: their own rate, or the rate of their role.</summary>
    public double RateOf(ProjectResource r) => r.Rate > 0 ? r.Rate : RoleOf(r)?.Rate ?? 0;

    /// <summary>Removes a person and every assignment to them.</summary>
    public void RemoveResource(int id)
    {
        Resources.RemoveAll(r => r.Id == id);
        foreach (var t in Tasks) t.Assignments.RemoveAll(a => a.ResourceId == id);
    }

    /// <summary>Removes a role; the people who had it are left without a role.</summary>
    public void RemoveRole(int id)
    {
        Roles.RemoveAll(r => r.Id == id);
        foreach (var r in Resources.Where(r => r.RoleId == id)) r.RoleId = null;
    }

    /// <summary>Work in hours and planned cost per person, over the leaf tasks (call after Schedule()).</summary>
    public Dictionary<int, (double Hours, double Cost)> TotalsByResource()
    {
        var map = Resources.ToDictionary(r => r.Id, _ => (Hours: 0.0, Cost: 0.0));
        foreach (var t in Tasks.Where(t => !t.IsSummary))
            foreach (var a in t.Assignments)
            {
                if (!map.TryGetValue(a.ResourceId, out var cur)) continue;
                var h = t.DurationDays * Calendar.HoursPerDay * a.Units;
                map[a.ResourceId] = (cur.Hours + h, cur.Cost + h * RateOf(Resources.First(r => r.Id == a.ResourceId)));
            }
        return map;
    }

    /// <summary>Work, cost and head count per role; people without a role are grouped under a null role.</summary>
    public List<(ProjectRole? Role, double Hours, double Cost, int People)> TotalsByRole()
    {
        var byRes = TotalsByResource();
        var list = new List<(ProjectRole?, double, double, int)>();
        foreach (var role in Roles)
        {
            var people = Resources.Where(r => r.RoleId == role.Id).ToList();
            list.Add((role, people.Sum(p => byRes[p.Id].Hours), people.Sum(p => byRes[p.Id].Cost), people.Count));
        }
        var none = Resources.Where(r => RoleOf(r) == null).ToList();
        if (none.Count > 0) list.Add((null, none.Sum(p => byRes[p.Id].Hours), none.Sum(p => byRes[p.Id].Cost), none.Count));
        return list;
    }

    public double TotalCost() => Tasks.Where(t => !t.IsSummary).Sum(Cost);

    /// <summary>Board column of a task, from its completion.</summary>
    public static TaskStatus StatusOf(ProjectTask t) => t.PercentComplete >= 100 ? TaskStatus.Done : t.PercentComplete > 0 ? TaskStatus.InProgress : TaskStatus.NotStarted;

    /// <summary>Moves a task to a board column: 0%, 25% (kept if already in progress) or 100%.</summary>
    public static void SetStatus(ProjectTask t, TaskStatus s)
    {
        t.PercentComplete = s switch
        {
            TaskStatus.NotStarted => 0,
            TaskStatus.Done => 100,
            _ => t.PercentComplete is > 0 and < 100 ? t.PercentComplete : 25,
        };
    }

    /// <summary>Remembers the current dates as the baseline of every task.</summary>
    public void SetBaseline() => Baselines.Set(this, 0);

    /// <summary>Total work in hours of a task (duration × calendar hours × assigned units); summaries add their children.</summary>
    public double WorkHours(ProjectTask t)
    {
        if (t.IsSummary) return Tasks.Where(x => x.ParentId == t.Id).Sum(WorkHours);
        return t.Assignments.Sum(a => t.DurationDays * Calendar.HoursPerDay * a.Units);
    }

    /// <summary>Planned cost of a task (work × hourly rate of each resource).</summary>
    public double Cost(ProjectTask t)
    {
        if (t.IsSummary) return Tasks.Where(x => x.ParentId == t.Id).Sum(Cost);
        return t.Assignments.Sum(a => t.DurationDays * Calendar.HoursPerDay * a.Units * (Resources.FirstOrDefault(r => r.Id == a.ResourceId) is { } res ? RateOf(res) : 0));
    }

    /// <summary>Tasks to show, in order: those under a collapsed summary are skipped. Call after Schedule() so parents are known.</summary>
    public List<ProjectTask> VisibleTasks()
    {
        var hidden = new HashSet<int>();
        var list = new List<ProjectTask>(Tasks.Count);
        foreach (var t in Tasks)
        {
            if (t.ParentId is { } pid && (hidden.Contains(pid) || (Find(pid)?.IsCollapsed ?? false))) { hidden.Add(t.Id); continue; }
            list.Add(t);
        }
        return list;
    }

    /// <summary>Gives the tasks ids 1..n in list order (so the id equals the row number) and updates every link that points to them.</summary>
    public void Renumber()
    {
        var map = new Dictionary<int, int>();
        for (var i = 0; i < Tasks.Count; i++) map[Tasks[i].Id] = i + 1;
        foreach (var t in Tasks)
        {
            var kept = t.Predecessors.Where(d => map.ContainsKey(d.TaskId)).Select(d => d with { TaskId = map[d.TaskId] }).ToList();
            t.Predecessors.Clear();
            t.Predecessors.AddRange(kept);
        }
        for (var i = 0; i < Tasks.Count; i++) Tasks[i].Id = i + 1;
    }

    /// <summary>Index of the last task in the outline subtree that starts at <paramref name="index"/>.</summary>
    public int SubtreeEnd(int index)
    {
        var level = Tasks[index].OutlineLevel;
        var end = index;
        while (end + 1 < Tasks.Count && Tasks[end + 1].OutlineLevel > level) end++;
        return end;
    }

    /// <summary>Recalculates outline, dates, slack and the critical path of every task.</summary>
    public ScheduleResult Schedule() => Scheduler.Run(this);

    /// <summary>Is the person at work on this day? Own weekdays and own country holidays count; absences are separate.</summary>
    public bool IsWorkingFor(ProjectResource r, DateTime d)
    {
        d = d.Date;
        if (!(r.WorkingDays ?? Calendar.WorkingDays).Contains(d.DayOfWeek)) return false;
        return r.HolidayCountry != null ? !HolidayCatalog.IsHoliday(r.HolidayCountry, d, r.HolidayRegion) : !Calendar.Holidays.Contains(d);
    }
}
