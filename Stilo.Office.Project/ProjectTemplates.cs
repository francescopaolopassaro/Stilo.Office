namespace Stilo.Office.Project;

/// <summary>What the user chooses in the "new project" wizard.</summary>
public sealed record NewProjectOptions(string Kind, string Name, DateTime Start, string Currency, double Budget, double Revenue, string? Country = null);

/// <summary>Starting points for a new project: a blank plan, or a ready-made outline for a common kind of project.</summary>
public static class ProjectTemplates
{
    public static readonly string[] Kinds = ["blank", "software", "marketing", "event", "sample"];

    private sealed record T(string Key, double Days, int Role = -1, bool Milestone = false);
    private sealed record Phase(string Key, T[] Tasks);

    private static readonly (string Key, double Rate)[] Roles =
    [
        ("manager", 60), ("developer", 55), ("designer", 50), ("tester", 45), ("specialist", 45),
    ];

    // Role indexes: 0 manager, 1 developer, 2 designer, 3 tester, 4 specialist
    private static IEnumerable<Phase> PhasesOf(string kind) => kind switch
    {
        "software" =>
        [
            new("analysis", [new("requirements", 5, 0), new("design", 6, 2), new("approved", 0, 0, true)]),
            new("build", [new("development", 15, 1), new("testing", 7, 3)]),
            new("release", [new("release", 2, 1), new("handover", 3, 0), new("golive", 0, 0, true)]),
        ],
        "marketing" =>
        [
            new("strategy", [new("goals", 3, 0), new("audience", 4, 4), new("strategyApproved", 0, 0, true)]),
            new("production", [new("content", 8, 2), new("channels", 3, 4)]),
            new("campaign", [new("launch", 1, 4), new("run", 10, 4), new("results", 3, 0)]),
        ],
        "event" =>
        [
            new("planning", [new("venue", 5, 0), new("program", 4, 4), new("budgetApproved", 0, 0, true)]),
            new("promotion", [new("invitations", 4, 4), new("registrations", 10, 4)]),
            new("delivery", [new("logistics", 3, 4), new("eventDay", 1, 0), new("wrapUp", 2, 0)]),
        ],
        _ => [],
    };

    /// <param name="tr">Translates a key such as "tpl.t.design" (the app adds its own prefix).</param>
    public static ProjectPlan Create(NewProjectOptions o, Func<string, string> tr)
    {
        var start = o.Start.Date;
        ProjectPlan p;
        if (o.Kind == "sample") p = SampleProject.Create(o.Name, start);
        else
        {
            p = new ProjectPlan { Name = o.Name, Start = start };
            var phases = PhasesOf(o.Kind).ToList();
            if (phases.Count > 0)
            {
                var used = phases.SelectMany(f => f.Tasks).Select(t => t.Role).Where(r => r >= 0).Distinct().ToList();
                // roles exist in the plan (so rates are ready); people are added by the user
                foreach (var r in used.OrderBy(r => r)) p.AddRole(tr("tpl.role." + Roles[r].Key), Roles[r].Rate);
                ProjectTask? prev = null;
                foreach (var ph in phases)
                {
                    p.AddTask(tr("tpl.phase." + ph.Key), 0, 1);
                    foreach (var t in ph.Tasks)
                    {
                        var task = p.AddTask(tr("tpl.t." + t.Key), t.Milestone ? 0 : t.Days, 2);
                        if (prev != null) task.Predecessors.Add(new Dependency(prev.Id, DependencyType.FinishToStart, 0));
                        prev = task;
                    }
                }
            }
        }
        p.Currency = Currencies.Find(o.Currency).Code;
        if (o.Budget > 0) p.Budget = o.Budget;
        if (o.Revenue > 0) p.Revenue = o.Revenue;
        p.Schedule();
        p.Kind = o.Kind;
        if (!string.IsNullOrEmpty(o.Country)) { HolidayCatalog.Apply(p.Calendar, o.Country, HolidayCatalog.YearsOf(p), id => tr("hol." + id)); p.Schedule(); }
        return p;
    }
}
