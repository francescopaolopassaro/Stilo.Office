using System.Text.Json;
using System.Text.Json.Serialization;

namespace Stilo.Office.Project;

/// <summary>Native Stilo project file (.sprj): a readable JSON document.</summary>
public static class ProjectFile
{
    public const string Extension = ".sprj";
    private const int Version = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed class PlanDto
    {
        public int Version { get; set; } = ProjectFile.Version;
        public string Name { get; set; } = "";
        public string? Kind { get; set; }
        public DateTime Start { get; set; }
        public double HoursPerDay { get; set; } = 8;
        public int[] WorkingDays { get; set; } = Array.Empty<int>();
        public DateTime[] Holidays { get; set; } = Array.Empty<DateTime>();
        public List<HolidayDto> HolidayNames { get; set; } = new();
        public string? Country { get; set; }
        public string? Region { get; set; }
        public string Currency { get; set; } = "EUR";
        public double Budget { get; set; }
        public double Revenue { get; set; }
        public double TargetMarginPct { get; set; } = 15;
        public double CloudBudget { get; set; }
        public double AiBudget { get; set; }
        public int? AiOwnerId { get; set; }
        public DateTime? StatusDate { get; set; }
        public List<CostItem> CostItems { get; set; } = new();
        public List<Absence> Absences { get; set; } = new();
        public List<Meeting> Meetings { get; set; } = new();
        public List<ProjectOffice> Offices { get; set; } = new();
        public List<ProjectRisk> Risks { get; set; } = new();
        public List<TimeEntry> TimeEntries { get; set; } = new();
        public List<Adr> Adrs { get; set; } = new();
        public DevOpsLink? DevOps { get; set; }
        public List<CustomField> CustomFields { get; set; } = new();
        public List<SavedView> Views { get; set; } = new();
        public double CriticalSlackDays { get; set; }
        public List<Runbook> Runbooks { get; set; } = new();
        public List<Specification> Specs { get; set; } = new();
        public List<RoleDto> Roles { get; set; } = new();
        public List<ResourceDto> Resources { get; set; } = new();
        public List<TaskDto> Tasks { get; set; } = new();
    }

    private sealed class RoleDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public double Rate { get; set; }
    }

    private sealed class HolidayDto { public DateTime Date { get; set; } public string Name { get; set; } = ""; }

    private sealed class ResourceDto
    {
        public WorkMode WorkMode { get; set; }
        public int? OfficeId { get; set; }
        public int? RoleId { get; set; }
        public string? Email { get; set; }
        public string? Notes { get; set; }
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public double Rate { get; set; }
        public double MaxUnits { get; set; } = 1;
        public int[]? WorkingDays { get; set; }
        public string? HolidayCountry { get; set; }
        public string? HolidayRegion { get; set; }
    }

    private sealed class AssignmentDto
    {
        public int Resource { get; set; }
        public double Units { get; set; } = 1;
    }

    private sealed class TaskDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public int Level { get; set; } = 1;
        public double Days { get; set; } = 1;
        public double Percent { get; set; }
        public string? Constraint { get; set; }
        public DateTime? ConstraintDate { get; set; }
        public DateTime? Deadline { get; set; }
        public string? Predecessors { get; set; }
        public List<AssignmentDto>? Assignments { get; set; }
        public string? Notes { get; set; }
        public bool Collapsed { get; set; }
        public Guid? CalendarId { get; set; }
        public double? ActualCost { get; set; }
        public int? DevOpsId { get; set; }
        public double? LevelDelay { get; set; }
        public List<int>? Pauses { get; set; }
        public Dictionary<int, BaselineDates>? Baselines { get; set; }
        public TaskType Type { get; set; }
        public double? FixedWorkHours { get; set; }
        public bool IsManual { get; set; }
        public Dictionary<int, string>? Custom { get; set; }
        public string? SubprojectPath { get; set; }
        public DevOpsSnapshot? DevOpsBase { get; set; }
        public DateTime? BaselineStart { get; set; }
        public DateTime? BaselineFinish { get; set; }
    }

    public static string ToJson(ProjectPlan p)
    {
        var dto = new PlanDto
        {
            Name = p.Name, Kind = p.Kind,
            Start = p.Start.Date,
            Currency = p.Currency, Budget = p.Budget, StatusDate = p.StatusDate, Revenue = p.Revenue, TargetMarginPct = p.TargetMarginPct, CloudBudget = p.CloudBudget, AiBudget = p.AiBudget, AiOwnerId = p.AiOwnerId,
            CostItems = p.CostItems, Absences = p.Absences, Meetings = p.Meetings, Offices = p.Offices, Risks = p.Risks, TimeEntries = p.TimeEntries, Adrs = p.Adrs, DevOps = p.DevOps, CustomFields = p.CustomFields, Views = p.Views, CriticalSlackDays = p.CriticalSlackDays, Runbooks = p.Runbooks, Specs = p.Specs,
            HoursPerDay = p.Calendar.HoursPerDay,
            WorkingDays = p.Calendar.WorkingDays.Select(d => (int)d).OrderBy(d => d).ToArray(),
            Holidays = p.Calendar.Holidays.OrderBy(d => d).ToArray(),
            HolidayNames = p.Calendar.HolidayNames.Select(kv => new HolidayDto { Date = kv.Key, Name = kv.Value }).ToList(), Country = p.Calendar.Country, Region = p.Calendar.Region,
            Roles = p.Roles.Select(r => new RoleDto { Id = r.Id, Name = r.Name, Rate = r.Rate }).ToList(),
            Resources = p.Resources.Select(r => new ResourceDto { Id = r.Id, Name = r.Name, Rate = r.Rate, MaxUnits = r.MaxUnits, RoleId = r.RoleId, Email = r.Email, Notes = r.Notes, WorkMode = r.WorkMode, OfficeId = r.OfficeId, WorkingDays = r.WorkingDays?.Select(d => (int)d).ToArray(), HolidayCountry = r.HolidayCountry, HolidayRegion = r.HolidayRegion }).ToList(),
            Tasks = p.Tasks.Select(t => new TaskDto
            {
                Id = t.Id, Name = t.Name, Level = t.OutlineLevel, Days = t.DurationDays, Percent = t.PercentComplete,
                Constraint = t.Constraint == ConstraintType.Asap ? null : t.Constraint.ToString(),
                ConstraintDate = t.ConstraintDate, Deadline = t.Deadline,
                Predecessors = t.Predecessors.Count == 0 ? null : DependencyText.Format(t.Predecessors),
                Assignments = t.Assignments.Count == 0 ? null : t.Assignments.Select(a => new AssignmentDto { Resource = a.ResourceId, Units = a.Units }).ToList(),
                Notes = t.Notes, Collapsed = t.IsCollapsed, CalendarId = t.CalendarId, ActualCost = t.ActualCost, DevOpsId = t.DevOpsId, LevelDelay = t.LevelDelayDays > 0 ? t.LevelDelayDays : null, Pauses = t.Pauses.Count > 0 ? t.Pauses.ToList() : null, Baselines = t.Baselines.Count > 0 ? t.Baselines : null, Type = t.Type, FixedWorkHours = t.FixedWorkHours, IsManual = t.IsManual, Custom = t.Custom.Count > 0 ? t.Custom : null, SubprojectPath = t.SubprojectPath, DevOpsBase = t.DevOpsBase, BaselineStart = t.BaselineStart, BaselineFinish = t.BaselineFinish,
            }).ToList(),
        };
        return JsonSerializer.Serialize(dto, Options);
    }

    public static ProjectPlan FromJson(string json)
    {
        var dto = JsonSerializer.Deserialize<PlanDto>(json, Options) ?? throw new InvalidDataException("The project file is empty.");
        if (dto.Version > Version) throw new InvalidDataException("The project file was created by a newer version.");
        var p = new ProjectPlan { Name = dto.Name, Kind = dto.Kind, Start = dto.Start == default ? DateTime.Today : dto.Start };
        p.Calendar.HoursPerDay = dto.HoursPerDay <= 0 ? 8 : dto.HoursPerDay;
        if (dto.WorkingDays.Length > 0)
        {
            p.Calendar.WorkingDays.Clear();
            foreach (var d in dto.WorkingDays.Where(d => d is >= 0 and <= 6)) p.Calendar.WorkingDays.Add((DayOfWeek)d);
        }
        p.Currency = Currencies.Find(dto.Currency).Code; p.Budget = Math.Max(0, dto.Budget); p.StatusDate = dto.StatusDate; p.Revenue = Math.Max(0, dto.Revenue); p.TargetMarginPct = dto.TargetMarginPct; p.CloudBudget = Math.Max(0, dto.CloudBudget); p.AiBudget = Math.Max(0, dto.AiBudget); p.AiOwnerId = dto.AiOwnerId;
        p.CostItems.AddRange(dto.CostItems); p.Absences.AddRange(dto.Absences); p.Meetings.AddRange(dto.Meetings); p.Offices.AddRange(dto.Offices); p.Risks.AddRange(dto.Risks); p.TimeEntries.AddRange(dto.TimeEntries.Where(e => e.Hours > 0)); p.Adrs.AddRange(dto.Adrs); p.DevOps = dto.DevOps; p.CustomFields.AddRange(dto.CustomFields); p.Views.AddRange(dto.Views); p.CriticalSlackDays = dto.CriticalSlackDays; p.Runbooks.AddRange(dto.Runbooks); p.Specs.AddRange(dto.Specs);
        foreach (var h in dto.Holidays) p.Calendar.Holidays.Add(h.Date);
        foreach (var h in dto.HolidayNames) p.Calendar.HolidayNames[h.Date.Date] = h.Name;
        p.Calendar.Country = dto.Country; p.Calendar.Region = dto.Region;
        foreach (var r in dto.Roles) p.Roles.Add(new ProjectRole { Id = r.Id, Name = r.Name, Rate = r.Rate });
        foreach (var r in dto.Resources) p.Resources.Add(new ProjectResource { Id = r.Id, Name = r.Name, Rate = r.Rate, MaxUnits = r.MaxUnits, RoleId = r.RoleId, Email = r.Email, Notes = r.Notes, WorkMode = r.WorkMode, OfficeId = r.OfficeId, WorkingDays = r.WorkingDays is { Length: > 0 } w ? w.Where(d => d is >= 0 and <= 6).Select(d => (DayOfWeek)d).ToHashSet() : null, HolidayCountry = r.HolidayCountry, HolidayRegion = r.HolidayRegion });
        foreach (var t in dto.Tasks)
        {
            var task = new ProjectTask
            {
                Id = t.Id, Name = t.Name, OutlineLevel = Math.Max(1, t.Level), DurationDays = Math.Max(0, t.Days), PercentComplete = Math.Clamp(t.Percent, 0, 100),
                Constraint = Enum.TryParse<ConstraintType>(t.Constraint, out var c) ? c : ConstraintType.Asap,
                ConstraintDate = t.ConstraintDate, Deadline = t.Deadline, Notes = t.Notes, IsCollapsed = t.Collapsed, CalendarId = t.CalendarId, ActualCost = t.ActualCost, DevOpsId = t.DevOpsId, LevelDelayDays = t.LevelDelay ?? 0, Pauses = t.Pauses?.ToList() ?? new(), Baselines = t.Baselines ?? new(), Type = t.Type, FixedWorkHours = t.FixedWorkHours, IsManual = t.IsManual, Custom = t.Custom ?? new(), SubprojectPath = t.SubprojectPath, DevOpsBase = t.DevOpsBase,
                BaselineStart = t.BaselineStart, BaselineFinish = t.BaselineFinish,
            };
            if (DependencyText.TryParse(t.Predecessors, out var deps)) task.Predecessors.AddRange(deps);
            if (t.Assignments != null) task.Assignments.AddRange(t.Assignments.Select(a => new Assignment(a.Resource, a.Units)));
            p.Tasks.Add(task);
        }
        return p;
    }

    public static void Save(ProjectPlan p, string path) => File.WriteAllText(path, ToJson(p), new System.Text.UTF8Encoding(false));

    public static ProjectPlan Load(string path) => FromJson(File.ReadAllText(path));
}
