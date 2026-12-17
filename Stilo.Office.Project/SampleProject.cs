namespace Stilo.Office.Project;

/// <summary>Progetto di esempio (contenuto in inglese, come i modelli della home): punto di partenza per un nuovo progetto.</summary>
public static class SampleProject
{
    public static ProjectPlan Create(string name, DateTime? from = null)
    {
        var today = DateTime.Today;
        var ahead = ((int)DayOfWeek.Monday - (int)today.DayOfWeek + 7) % 7;
        var start = from?.Date ?? today.AddDays(ahead == 0 ? 7 : ahead);
        var p = new ProjectPlan { Name = name, Start = start };
        var pm = p.AddRole("Project manager", 48);
        var trainer = p.AddRole("Trainer", 42);
        var tech = p.AddRole("Technician", 55);
        var anna = p.AddResource("Anna Rossi"); anna.RoleId = pm.Id;
        var marco = p.AddResource("Marco Bianchi"); marco.RoleId = trainer.Id;
        var luca = p.AddResource("Luca Verdi"); luca.RoleId = tech.Id;
        var sofia = p.AddResource("Sofia Neri", 40); sofia.RoleId = trainer.Id;   // own rate overrides the role

        ProjectTask T(string title, double days, int level, params ProjectResource[] who)
        {
            var t = p.AddTask(title, days, level);
            foreach (var r in who) t.Assignments.Add(new Assignment(r.Id));
            return t;
        }
        void After(ProjectTask t, params (ProjectTask p, DependencyType type, double lag)[] deps)
        {
            foreach (var (pr, type, lag) in deps) t.Predecessors.Add(new Dependency(pr.Id, type, lag));
        }
        const DependencyType FS = DependencyType.FinishToStart, SS = DependencyType.StartToStart;

        T("Plan the program", 0, 1);
        var goals = T("Define goals and scope", 3, 2, anna); goals.PercentComplete = 100;
        var req = T("Collect requirements", 5, 2, marco); req.PercentComplete = 100; After(req, (goals, FS, 0));
        var design = T("Design the process", 6, 2, anna); design.PercentComplete = 60; After(design, (req, FS, 0));
        var approved = T("Plan approved", 0, 2); After(approved, (design, FS, 0));

        T("Prepare materials", 0, 1);
        var guide = T("Write the welcome guide", 4, 2, sofia); After(guide, (approved, FS, 0));
        var modules = T("Build training modules", 8, 2, luca, marco); After(modules, (approved, FS, 0));
        var platform = T("Set up the learning platform", 5, 2, luca); After(platform, (approved, SS, 2));
        var ready = T("Materials ready", 0, 2); After(ready, (guide, FS, 0), (modules, FS, 0), (platform, FS, 0));

        T("Run the pilot", 0, 1);
        var group = T("Select the pilot group", 2, 2, anna); After(group, (ready, FS, 0));
        var sessions = T("Deliver pilot sessions", 10, 2, sofia, marco); After(sessions, (group, FS, 0));
        var feedback = T("Collect feedback", 3, 2, anna); After(feedback, (sessions, SS, 5));

        T("Launch", 0, 1);
        var fixes = T("Fix the findings", 5, 2, luca); After(fixes, (feedback, FS, 0));
        var train = T("Train the HR team", 4, 2, sofia); After(train, (sessions, FS, 0));
        var live = T("Go live", 0, 2); After(live, (fixes, FS, 0), (train, FS, 0));

        // money, places and people availability
        p.Currency = "EUR"; p.Budget = 38000; p.Revenue = 42000; p.TargetMarginPct = 15; p.CloudBudget = 1500; p.AiBudget = 1500; p.AiOwnerId = anna.Id;
        var milan = new ProjectOffice { Id = 1, Name = "Milan HQ", Address = "Via Torino 12" };
        var rome = new ProjectOffice { Id = 2, Name = "Rome office", Address = "Via Appia 40" };
        p.Offices.Add(milan); p.Offices.Add(rome);
        anna.OfficeId = milan.Id; anna.WorkMode = WorkMode.Hybrid;
        marco.OfficeId = rome.Id; luca.WorkMode = WorkMode.Remote; sofia.OfficeId = milan.Id;
        var s0 = start;
        p.CostItems.Add(new CostItem { Id = 1, Name = "Training laptops (2)", Category = CostCategory.Equipment, Amount = 2400, Date = s0, OwnerId = luca.Id, Provider = "TechStore" });
        p.CostItems.Add(new CostItem { Id = 2, Name = "Learning platform licence", Category = CostCategory.License, Amount = 150, Date = s0, Monthly = true, Months = 6, OwnerId = luca.Id, Provider = "LMS Pro" });
        p.CostItems.Add(new CostItem { Id = 3, Name = "Coworking desks", Category = CostCategory.Office, Amount = 400, Date = s0, Monthly = true, Months = 3, OwnerId = anna.Id, Provider = "WorkHub" });
        p.CostItems.Add(new CostItem { Id = 4, Name = "Hosting of the platform", Category = CostCategory.Cloud, Amount = 220, Date = s0, Monthly = true, Months = 6, OwnerId = luca.Id, Provider = "Microsoft Azure" });
        p.CostItems.Add(new CostItem { Id = 5, Name = "AI writing assistant", Category = CostCategory.Ai, Amount = 180, Date = s0, Monthly = true, Months = 6, OwnerId = anna.Id, Provider = "Anthropic" });
        p.CostItems.Add(new CostItem { Id = 6, Name = "Travel to the Rome pilot", Category = CostCategory.Travel, Amount = 650, Date = s0.AddDays(35), OwnerId = marco.Id });
        p.Absences.Add(new Absence { Id = 1, ResourceId = marco.Id, Kind = AbsenceKind.Vacation, Start = s0.AddDays(14), End = s0.AddDays(18), Notes = "Summer break" });
        p.Absences.Add(new Absence { Id = 2, ResourceId = luca.Id, Kind = AbsenceKind.Leave, Start = s0.AddDays(8), End = s0.AddDays(8) });
        p.Meetings.Add(new Meeting { Id = 1, Title = "Kick-off", Start = s0.AddHours(10), Minutes = 90, Place = MeetingPlace.Office, OfficeId = milan.Id, Attendees = [anna.Id, marco.Id, luca.Id, sofia.Id] });
        p.Meetings.Add(new Meeting { Id = 2, Title = "Weekly status", Start = s0.AddDays(7).AddHours(9), Minutes = 30, Place = MeetingPlace.Online, Attendees = [anna.Id, luca.Id] });
        p.Risks.Add(new ProjectRisk { Id = 1, Title = "Pilot group not available on time", Probability = 3, Impact = 4, OwnerId = anna.Id, Mitigation = "Book the group at the kick-off." });
        p.Risks.Add(new ProjectRisk { Id = 2, Title = "Platform integration with the HR system", Probability = 4, Impact = 5, OwnerId = luca.Id, Mitigation = "Test an early prototype." });
        p.Risks.Add(new ProjectRisk { Id = 3, Title = "Trainers overbooked", Probability = 2, Impact = 3, OwnerId = marco.Id });

        p.Schedule();
        p.Adrs.Add(new Adr { Id = 1, Title = "Host the learning platform on a managed cloud service", Status = AdrStatus.Accepted, Date = p.Start, OwnerId = luca.Id,
            Context = "We need to launch in a few months with a small team and no spare operations capacity.", Decision = "Use a managed cloud platform with automatic scaling instead of our own servers.",
            Consequences = "Faster launch and fewer operations tasks; a monthly cost that grows with usage, to be followed in FinOps.", Alternatives = "Own servers; a managed hosting plan." });
        p.Adrs.Add(new Adr { Id = 2, Title = "Single sign-on with the HR directory", Status = AdrStatus.Proposed, Date = p.Start.AddDays(14), OwnerId = marco.Id, Context = "Employees should not manage another password." });
        p.Runbooks.Add(new Runbook { Id = 1, Title = "Restart the platform after an outage", Service = "Learning platform", Severity = RunbookSeverity.High, OwnerId = luca.Id, LastReviewed = p.Start,
            Trigger = "Monitoring reports the platform as unavailable for more than 5 minutes.",
            Steps = ["Check the status page of the cloud provider.", "Restart the application service.", "Verify login and one course page.", "Tell the users and note the cause."],
            Rollback = "Redeploy the previous release.", Contacts = "On-call engineer, then the project manager." });
        var spec = new Specification { Id = 1, Title = "Course enrolment", Version = "1.0", Status = SpecStatus.InReview, OwnerId = marco.Id, Goal = "Employees can enrol in a course and receive a confirmation.", Scope = "Enrolment, confirmation e-mail, waiting list." };
        spec.Requirements.Add(new SpecRequirement { Id = 1, Text = "An employee can enrol in a course with one click.", Priority = Priority.Must, Acceptance = "Enrolment appears in the employee's list immediately." });
        spec.Requirements.Add(new SpecRequirement { Id = 2, Text = "A confirmation e-mail is sent.", Priority = Priority.Should });
        p.Specs.Add(spec);
        return p;
    }
}
