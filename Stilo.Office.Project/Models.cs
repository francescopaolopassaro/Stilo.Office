namespace Stilo.Office.Project;

public enum DependencyType
{
    /// <summary>Finish-to-start: the successor starts after the predecessor finishes.</summary>
    FinishToStart,
    StartToStart,
    FinishToFinish,
    StartToFinish,
}

public enum ConstraintType
{
    /// <summary>As soon as possible (no constraint).</summary>
    Asap,
    StartNoEarlierThan,
    MustStartOn,
    /// <summary>The task must start by this date (a later start is reported).</summary>
    StartNoLaterThan,
    FinishNoEarlierThan,
    /// <summary>The task must finish by this date (a later finish is reported).</summary>
    FinishNoLaterThan,
    MustFinishOn,
}

/// <summary>A link to a predecessor task, with an optional lag (negative = lead) in working days.</summary>
public sealed record Dependency(int TaskId, DependencyType Type = DependencyType.FinishToStart, double LagDays = 0);

/// <summary>A job role with a standard hourly rate (a person without an own rate costs the rate of the role).</summary>
public sealed class ProjectRole
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Standard hourly rate.</summary>
    public double Rate { get; set; }
}

public enum TaskStatus
{
    NotStarted,
    InProgress,
    Done,
}

public sealed class ProjectResource
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Initials => Name.Length == 0 ? "?" : string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));
    /// <summary>Own hourly cost of the person; 0 means "use the rate of the role".</summary>
    public double Rate { get; set; }
    public int? RoleId { get; set; }
    public string? Email { get; set; }
    public WorkMode WorkMode { get; set; } = WorkMode.Office;
    /// <summary>Office where the person usually works (when the work mode involves an office).</summary>
    public int? OfficeId { get; set; }
    public string? Notes { get; set; }
    /// <summary>Maximum availability (1 = 100%).</summary>
    public double MaxUnits { get; set; } = 1;
    /// <summary>Own working weekdays (part-time); null = those of the project calendar.</summary>
    public HashSet<DayOfWeek>? WorkingDays { get; set; }
    /// <summary>Country whose public holidays this person follows (ISO code); null = the project holidays.</summary>
    public string? HolidayCountry { get; set; }
    /// <summary>Region of the person's country with its own holidays (null = only the national ones).</summary>
    public string? HolidayRegion { get; set; }
}

public sealed record Assignment(int ResourceId, double Units = 1);

public sealed class ProjectTask
{
    /// <summary>Actual cost incurred so far; null means "as planned for the work done".</summary>
    public double? ActualCost { get; set; }
    /// <summary>Id of the linked Azure DevOps work item.</summary>
    public int? DevOpsId { get; set; }
    /// <summary>Working days the task was postponed by resource levelling (0 = not delayed).</summary>
    public double LevelDelayDays { get; set; }
    /// <summary>Split task: working-day offsets from the start (1 = the day after it starts) on which the work is paused, put there by levelling so the person can do something else.</summary>
    public List<int> Pauses { get; set; } = new();
    /// <summary>Extra baselines 1..10 (baseline 0 is <see cref="BaselineStart"/> / <see cref="BaselineFinish"/>).</summary>
    public Dictionary<int, BaselineDates> Baselines { get; set; } = new();
    public TaskType Type { get; set; }
    /// <summary>For fixed-work tasks: the effort in hours; the duration follows the people assigned.</summary>
    public double? FixedWorkHours { get; set; }
    /// <summary>Manual scheduling: the task stays on its start date (<see cref="ConstraintDate"/>) whatever its predecessors do.</summary>
    public bool IsManual { get; set; }
    /// <summary>Values of the project's custom fields, by field id.</summary>
    public Dictionary<int, string> Custom { get; set; } = new();
    /// <summary>File of the project this summary task was inserted from.</summary>
    public string? SubprojectPath { get; set; }
    /// <summary>What the work item looked like at the last synchronisation (the common ancestor of the three-way comparison).</summary>
    public DevOpsSnapshot? DevOpsBase { get; set; }
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Depth in the outline (1 = top level). A task is a summary when the next task is deeper.</summary>
    public int OutlineLevel { get; set; } = 1;
    /// <summary>Duration in working days; 0 makes the task a milestone. Ignored for summary tasks.</summary>
    public double DurationDays { get; set; } = 1;
    public double PercentComplete { get; set; }
    public ConstraintType Constraint { get; set; }
    public DateTime? ConstraintDate { get; set; }
    public DateTime? Deadline { get; set; }
    public List<Dependency> Predecessors { get; } = new();
    public List<Assignment> Assignments { get; } = new();
    public string? Notes { get; set; }
    /// <summary>View state kept in the file: a summary task whose children are hidden.</summary>
    public bool IsCollapsed { get; set; }
    /// <summary>Id of the Calendar event created for this task (so sending it again updates the event instead of duplicating it).</summary>
    public Guid? CalendarId { get; set; }

    public DateTime? BaselineStart { get; set; }
    public DateTime? BaselineFinish { get; set; }

    // ---- computed by ProjectPlan.Schedule() ----
    public string Wbs { get; internal set; } = string.Empty;
    public bool IsSummary { get; internal set; }
    public int? ParentId { get; internal set; }
    public DateTime Start { get; internal set; }
    /// <summary>Last working day of the task (equals Start for milestones).</summary>
    public DateTime Finish { get; internal set; }
    /// <summary>Length in working days: the duration of a task, the span of its children for a summary.</summary>
    public double SpanDays { get; internal set; }
    /// <summary>Days inside the task on which the work is paused (split task), computed by the scheduler.</summary>
    public List<DateTime> PausedDates { get; internal set; } = new();
    /// <summary>True on the days the task is really being worked on: inside its dates and not on a paused day.</summary>
    public bool IsActiveOn(DateTime d) => d.Date >= Start.Date && d.Date <= Finish.Date && !PausedDates.Contains(d.Date);
    /// <summary>Total slack in working days.</summary>
    public double SlackDays { get; internal set; }
    public bool IsCritical { get; internal set; }
    public bool IsMilestone => !IsSummary && DurationDays <= 0;
    public bool IsComplete => PercentComplete >= 100;

    internal double Es, Ef, Ls, Lf;
}

public sealed class ScheduleResult
{
    public bool Success => Errors.Count == 0;
    public List<string> Errors { get; } = new();
    public List<string> Warnings { get; } = new();
    public DateTime Start { get; internal set; }
    public DateTime Finish { get; internal set; }
    public IReadOnlyList<int> CriticalPath { get; internal set; } = Array.Empty<int>();
}
