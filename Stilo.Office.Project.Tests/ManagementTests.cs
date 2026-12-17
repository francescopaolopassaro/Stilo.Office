using Xunit;
using System.IO.Compression;
using Stilo.Office.Project;

namespace Stilo.Office.Project.Tests;

public class ManagementTests
{
    // 10 working days, one person at 100/h * 8h = 8000 total labour; the project starts on a Monday
    private static (ProjectPlan P, ProjectResource R) Base()
    {
        var p = new ProjectPlan { Name = "T", Start = new DateTime(2026, 1, 5) };
        var r = p.AddResource("Anna", 100);
        var t = p.AddTask("Work", 10);
        t.Assignments.Add(new Assignment(r.Id));
        p.Schedule();
        return (p, r);
    }

    [Fact]
    public void EvmWithNothingDoneAfterHalfTime()
    {
        var (p, _) = Base();
        p.StatusDate = new DateTime(2026, 1, 9);   // 5 of 10 working days
        var e = Economics.Compute(p);
        Assert.Equal(8000, e.Bac);
        Assert.Equal(4000, e.Pv, 3);
        Assert.Equal(0, e.Ev);
        Assert.Equal(0, e.Spi, 3);
    }

    [Fact]
    public void EvmWhenHalfDoneOnTimeAndCostsMore()
    {
        var (p, _) = Base();
        p.StatusDate = new DateTime(2026, 1, 9);
        p.Tasks[0].PercentComplete = 50;
        p.Tasks[0].ActualCost = 5000;
        var e = Economics.Compute(p);
        Assert.Equal(1.0, e.Spi, 3);
        Assert.Equal(4000.0 / 5000.0, e.Cpi, 3);
        Assert.Equal(5000 + (8000 - 4000) / 0.8, e.Eac, 3);
        Assert.Equal(e.Bac - e.Eac, e.Vac, 3);
    }

    [Fact]
    public void MarginAndLossAreReported()
    {
        var (p, _) = Base();
        p.StatusDate = new DateTime(2026, 1, 9);
        p.Revenue = 10000;
        Assert.Equal(2000, Economics.Compute(p).PlannedMargin, 3);
        Assert.DoesNotContain(Health.Analyze(p), a => a.Code is "lowMargin" or "loss");   // 20% >= 15%
        p.Revenue = 7000;
        p.Tasks[0].PercentComplete = 50; p.Tasks[0].ActualCost = 5000;
        var e = Economics.Compute(p);
        Assert.True(e.ForecastMargin < 0);
        Assert.Contains(Health.Analyze(p), a => a.Code == "loss" && a.Level == AlertLevel.Critical);
    }

    [Fact]
    public void FixedAndMonthlyCostsFeedTheBudget()
    {
        var (p, _) = Base();
        p.CostItems.Add(new CostItem { Id = 1, Name = "Laptop", Category = CostCategory.Equipment, Amount = 1500, Date = new DateTime(2026, 1, 5) });
        p.CostItems.Add(new CostItem { Id = 2, Name = "Licence", Category = CostCategory.License, Amount = 100, Date = new DateTime(2026, 1, 5), Monthly = true, Months = 6 });
        Assert.Equal(1500 + 600, Economics.ItemsCost(p));
        Assert.Equal(8000 + 2100, Economics.Compute(p).Bac);
        var byCat = Economics.ByCategory(p).ToDictionary(x => x.Key, x => x.Value);
        Assert.Equal(1500, byCat["equipment"]);
        Assert.Equal(600, byCat["license"]);
        Assert.Equal(p.CostItems.Sum(i => i.Total) + 8000, Economics.ByMonth(p).Sum(m => m.Value), 3);
    }

    [Fact]
    public void FinOpsProjectsUsageAndFlagsCap()
    {
        var (p, r) = Base();
        p.StatusDate = new DateTime(2026, 2, 20);                      // 2 months elapsed
        p.CloudBudget = 3000;
        p.CostItems.Add(new CostItem { Id = 1, Name = "Cloud", Category = CostCategory.Cloud, Provider = "X", Amount = 500, Date = new DateTime(2026, 1, 1), Monthly = true, Months = 6, ActualToDate = 1400, OwnerId = r.Id });
        var f = Economics.FinOps(p, CostCategory.Cloud);
        Assert.Equal(3000, f.Planned);
        Assert.Equal(1400, f.Actual);
        Assert.Equal(1400.0 / 2 * 6, f.Forecast, 3);                   // 4200 at the current pace
        Assert.True(f.OverCap);
        Assert.Equal(0, f.WithoutOwner);
        Assert.Contains(Health.Analyze(p), a => a.Code == "cloudOverCap" && a.Level == AlertLevel.Critical);
    }

    [Fact]
    public void AiNeedsAnAccountablePerson()
    {
        var (p, r) = Base();
        p.CostItems.Add(new CostItem { Id = 1, Name = "LLM API", Category = CostCategory.Ai, Amount = 200, Date = new DateTime(2026, 1, 5) });
        Assert.Contains(Health.Analyze(p), a => a.Code == "aiNoOwner");
        p.AiOwnerId = r.Id;
        Assert.DoesNotContain(Health.Analyze(p), a => a.Code == "aiNoOwner");
        Assert.Contains(Health.Analyze(p), a => a.Code == "aiItemNoOwner");
    }

    [Fact]
    public void LateTaskAndOverloadSuggestMorePeople()
    {
        var (p, r) = Base();
        p.StatusDate = new DateTime(2026, 2, 2);                       // well after the finish
        var role = p.AddRole("Dev", 100); r.RoleId = role.Id;
        var t2 = p.AddTask("Parallel", 10);
        t2.Assignments.Add(new Assignment(r.Id));                      // same person, same days
        p.Schedule();
        var a = Health.Analyze(p);
        Assert.Contains(a, x => x.Code == "late");
        Assert.Contains(a, x => x.Code == "overload");
        Assert.Contains(a, x => x.Code == "addPeople" && (string)x.Args[0] == "Dev");
    }

    [Fact]
    public void AbsenceBlocksAssignedPersonAndMeeting()
    {
        var (p, r) = Base();
        p.StatusDate = new DateTime(2026, 1, 5);
        p.Absences.Add(new Absence { Id = 1, ResourceId = r.Id, Kind = AbsenceKind.Sick, Start = new DateTime(2026, 1, 7), End = new DateTime(2026, 1, 8) });
        p.Meetings.Add(new Meeting { Id = 1, Title = "Kick-off", Start = new DateTime(2026, 1, 7, 10, 0, 0), Attendees = [r.Id], Place = MeetingPlace.Online });
        Assert.Equal(2, Health.AbsentDays(p, r.Id, new DateTime(2026, 1, 5), new DateTime(2026, 1, 16)));
        var a = Health.Analyze(p);
        Assert.Contains(a, x => x.Code == "absent" && (int)x.Args[2] == 2);
        Assert.Contains(a, x => x.Code == "meetingAbsent");
    }

    [Fact]
    public void CurrencyIsWrittenWithItsSymbol()
    {
        var p = new ProjectPlan { Currency = "EUR" };
        Assert.EndsWith("€", p.Money(1234));
        p.Currency = "USD";
        Assert.StartsWith("$", p.Money(1234));
        Assert.Equal("EUR", Currencies.Find("zzz").Code);
        Assert.True(Currencies.All.Length >= 15);
    }

    [Fact]
    public void NewDataSurvivesTheFile()
    {
        var (p, r) = Base();
        p.Currency = "GBP"; p.Budget = 9000; p.Revenue = 12000; p.CloudBudget = 100; p.AiBudget = 50; p.AiOwnerId = r.Id; p.TargetMarginPct = 20;
        var o = new ProjectOffice { Id = 1, Name = "Milan", Address = "Via Roma 1" }; p.Offices.Add(o);
        r.WorkMode = WorkMode.Hybrid; r.OfficeId = o.Id;
        p.CostItems.Add(new CostItem { Id = 1, Name = "GPU", Category = CostCategory.Ai, Amount = 10, OwnerId = r.Id, Provider = "V", ActualToDate = 4 });
        p.Absences.Add(new Absence { Id = 1, ResourceId = r.Id, Kind = AbsenceKind.Vacation });
        p.Meetings.Add(new Meeting { Id = 1, Title = "M", Place = MeetingPlace.Office, OfficeId = o.Id, Attendees = [r.Id] });
        p.Risks.Add(new ProjectRisk { Id = 1, Title = "R", Probability = 4, Impact = 5, Status = RiskStatus.Open });
        p.Tasks[0].ActualCost = 123;
        var json = ProjectFile.ToJson(p);
        Assert.Contains("\"Hybrid\"", json);
        var b = ProjectFile.FromJson(json);
        Assert.Equal("GBP", b.Currency); Assert.Equal(12000, b.Revenue); Assert.Equal(20, b.TargetMarginPct); Assert.Equal(r.Id, b.AiOwnerId);
        Assert.Equal(WorkMode.Hybrid, b.Resources[0].WorkMode); Assert.Equal(o.Id, b.Resources[0].OfficeId);
        Assert.Equal(CostCategory.Ai, b.CostItems[0].Category); Assert.Equal(4, b.CostItems[0].ActualToDate);
        Assert.Equal(AbsenceKind.Vacation, b.Absences[0].Kind);
        Assert.Equal(MeetingPlace.Office, b.Meetings[0].Place); Assert.Equal(20, b.Risks[0].Score);
        Assert.Equal(123, b.Tasks[0].ActualCost);
        Assert.Equal("Milan", b.Offices[0].Name);
    }

    [Fact]
    public void ExcelWorkbookIsWellFormed()
    {
        var (p, r) = Base();
        p.Revenue = 12000; p.Currency = "EUR";
        p.CostItems.Add(new CostItem { Id = 1, Name = "Cloud <test> & more", Category = CostCategory.Cloud, Amount = 10 });
        var bytes = ExcelExport.ToBytes(p, k => k);
        using var z = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        var names = z.Entries.Select(e => e.FullName).ToList();
        Assert.Contains("xl/workbook.xml", names);
        Assert.Equal(14, names.Count(n => n.StartsWith("xl/worksheets/sheet")));
        foreach (var e in z.Entries.Where(e => e.FullName.EndsWith(".xml") || e.FullName.EndsWith(".rels")))
        {
            using var s = e.Open();
            System.Xml.Linq.XDocument.Load(s);   // every part must be valid XML
        }
        using var sh = new StreamReader(z.GetEntry("xl/worksheets/sheet5.xml")!.Open());
        Assert.Contains("Cloud &lt;test&gt; &amp; more", sh.ReadToEnd());
    }
}

public class TemplateTests
{
    [Theory]
    [InlineData("blank")]
    [InlineData("software")]
    [InlineData("marketing")]
    [InlineData("event")]
    [InlineData("sample")]
    public void EveryKindSchedulesAndKeepsTheAnswers(string kind)
    {
        var start = new DateTime(2027, 3, 1);
        var p = ProjectTemplates.Create(new NewProjectOptions(kind, "My project", start, "USD", 5000, 9000), k => "[" + k + "]");
        Assert.Equal("My project", p.Name);
        Assert.Equal("USD", p.Currency);
        Assert.Equal(5000, p.Budget);
        Assert.Equal(9000, p.Revenue);
        Assert.True(p.Schedule().Success);
        if (kind == "blank") Assert.Empty(p.Tasks);
        else
        {
            Assert.NotEmpty(p.Tasks);
            Assert.Equal(start, p.Tasks.Min(t => t.Start));
            Assert.All(p.Tasks, t => Assert.True(p.Calendar.IsWorking(t.Start)));
        }
        if (kind is "software" or "marketing" or "event")
        {
            Assert.All(p.Roles, r => Assert.True(r.Rate > 0));
            Assert.Contains(p.Tasks, t => t.IsMilestone);
            Assert.Contains(p.Tasks, t => t.IsSummary);
            Assert.All(p.Tasks.Where(t => t.Name.StartsWith("[tpl.")), t => Assert.True(t.Name.Length > 5));
        }
    }
}

public class TimesheetTests
{
    private static (ProjectPlan P, ProjectResource R, ProjectTask T) Make()
    {
        var p = new ProjectPlan { Name = "TS", Start = new DateTime(2026, 3, 2) };   // a Monday
        var r = p.AddResource("Anna", 50);
        var t = p.AddTask("Work", 10);
        t.Assignments.Add(new Assignment(r.Id));
        p.Schedule();
        return (p, r, t);
    }

    [Fact]
    public void HoursAreStoredAndZeroRemovesThem()
    {
        var (p, r, t) = Make();
        Timesheet.Set(p, r.Id, t.Id, new DateTime(2026, 3, 3), 6.5);
        Assert.Equal(6.5, Timesheet.Get(p, r.Id, t.Id, new DateTime(2026, 3, 3)));
        Timesheet.Set(p, r.Id, t.Id, new DateTime(2026, 3, 3), 4);
        Assert.Single(p.TimeEntries);
        Timesheet.Set(p, r.Id, t.Id, new DateTime(2026, 3, 3), 0);
        Assert.Empty(p.TimeEntries);
        Timesheet.Set(p, r.Id, t.Id, new DateTime(2026, 3, 3), 99);
        Assert.Equal(24, p.TimeEntries[0].Hours);
    }

    [Fact]
    public void PlannedHoursSkipWeekendsAbsencesAndOtherPeople()
    {
        var (p, r, t) = Make();
        Assert.Equal(8, Timesheet.PlannedOn(p, r, t, new DateTime(2026, 3, 4)));
        Assert.Equal(0, Timesheet.PlannedOn(p, r, t, new DateTime(2026, 3, 7)));            // Saturday
        p.Absences.Add(new Absence { Id = 1, ResourceId = r.Id, Kind = AbsenceKind.Sick, Start = new DateTime(2026, 3, 5), End = new DateTime(2026, 3, 5) });
        Assert.Equal(0, Timesheet.PlannedOn(p, r, t, new DateTime(2026, 3, 5)));
        Assert.Equal(0, Timesheet.PlannedOn(p, r, t, new DateTime(2026, 4, 1)));            // after the task
    }

    [Fact]
    public void ReportTotalsAndCostFollowTheBookedHours()
    {
        var (p, r, t) = Make();
        Timesheet.Set(p, r.Id, t.Id, new DateTime(2026, 3, 2), 8);
        Timesheet.Set(p, r.Id, t.Id, new DateTime(2026, 3, 3), 10);
        var rep = Timesheet.Build(p, 2026, 3, r.Id);
        Assert.Single(rep.Lines);
        Assert.Equal(31, rep.Days);
        Assert.Equal(80, rep.PlannedTotal);              // 10 days x 8h
        Assert.Equal(18, rep.ActualTotal);
        Assert.Equal(18 * 50, rep.Cost);
        Assert.Equal(10, rep.DayTotals()[2]);
        Assert.Equal(-62, rep.Lines[0].Variance);
    }

    [Fact]
    public void BookedHoursBecomeTheActualCostOfTheProject()
    {
        var (p, r, t) = Make();
        t.PercentComplete = 50;
        var before = Economics.Compute(p).Ac;            // as planned for the work done: 4000 * 0.5 = 2000
        Assert.Equal(2000, before);
        Timesheet.Set(p, r.Id, t.Id, new DateTime(2026, 3, 2), 8);
        Timesheet.Set(p, r.Id, t.Id, new DateTime(2026, 3, 3), 8);
        Assert.Equal(800, Economics.Compute(p).Ac);      // 16h x 50
        Assert.Equal(16, Timesheet.ActualHours(p, t.Id));
    }

    [Fact]
    public void ReportCoversWholeTeamAndExportsEveryFormat()
    {
        var (p, r, t) = Make();
        var b = p.AddResource("Marco", 40);
        t.Assignments.Add(new Assignment(b.Id, 0.5));
        Timesheet.Set(p, r.Id, t.Id, new DateTime(2026, 3, 2), 8);
        Timesheet.Set(p, b.Id, t.Id, new DateTime(2026, 3, 2), 4);
        var rep = Timesheet.Build(p, 2026, 3);
        Assert.Equal(2, rep.Lines.Count);
        Assert.Equal(12, rep.ActualTotal);
        ExcelExport.Translate tr = k => k;
        foreach (var (id, _) in TimesheetExport.Formats)
        {
            var bytes = TimesheetExport.Export(rep, id, tr);
            Assert.True(bytes.Length > 50, id);
        }
        using var z = new System.IO.Compression.ZipArchive(new MemoryStream(TimesheetExport.ToXlsx(rep, tr)));
        foreach (var e in z.Entries.Where(e => e.FullName.EndsWith(".xml") || e.FullName.EndsWith(".rels")))
        { using var s = e.Open(); System.Xml.Linq.XDocument.Load(s); }
        Assert.Contains("Anna;", TimesheetExport.ToCsv(rep, tr));
        Assert.Contains("<table>", TimesheetExport.ToHtml(rep, tr));
        Assert.Contains("\"actualHours\": 12", TimesheetExport.ToJson(rep));
    }

    [Fact]
    public void EntriesSurviveTheFile()
    {
        var (p, r, t) = Make();
        Timesheet.Set(p, r.Id, t.Id, new DateTime(2026, 3, 9), 7.5);
        var back = ProjectFile.FromJson(ProjectFile.ToJson(p));
        Assert.Equal(7.5, Timesheet.Get(back, r.Id, t.Id, new DateTime(2026, 3, 9)));
    }
}

public class DocumentationTests
{
    private static ProjectPlan Make()
    {
        var p = new ProjectPlan { Name = "Docs", Start = new DateTime(2026, 3, 2) };
        var a = p.AddResource("Anna");
        p.Adrs.Add(new Adr { Id = 1, Title = "Use PostgreSQL", Status = AdrStatus.Accepted, Date = new DateTime(2026, 3, 1), OwnerId = a.Id, Context = "We need a relational store.", Decision = "PostgreSQL 16.", Consequences = "Ops must run backups." });
        p.Adrs.Add(new Adr { Id = 2, Title = "Use MySQL", Status = AdrStatus.Superseded, SupersededBy = 1 });
        p.Runbooks.Add(new Runbook { Id = 1, Title = "Database failover", Service = "DB", Severity = RunbookSeverity.Critical, OwnerId = a.Id, Steps = ["Check replica lag", "Promote replica", "Update the DNS"], Rollback = "Demote and resync.", LastReviewed = new DateTime(2025, 1, 1), ReviewEveryDays = 90 });
        var t = p.AddTask("Build API", 5);
        var s = new Specification { Id = 1, Title = "Public API", Version = "2.1", Status = SpecStatus.Approved, OwnerId = a.Id, Goal = "Expose the data." };
        s.Requirements.Add(new SpecRequirement { Id = 1, Text = "List items | paged", Priority = Priority.Must, Acceptance = "Returns 200 in < 300 ms", TaskId = t.Id });
        s.Requirements.Add(new SpecRequirement { Id = 2, Text = "Export CSV", Priority = Priority.Must });
        s.Requirements.Add(new SpecRequirement { Id = 3, Text = "Dark mode", Priority = Priority.Could, Done = true });
        p.Specs.Add(s);
        p.Schedule();
        return p;
    }

    [Fact]
    public void AdrIsWrittenInMadrLayout()
    {
        var p = Make();
        var md = DocsExport.AdrMarkdown(p, p.Adrs[0], k => "{" + k + "}");
        Assert.StartsWith("# ADR-001: Use PostgreSQL", md);
        Assert.Contains("{md.context}", md);
        Assert.Contains("PostgreSQL 16.", md);
        Assert.Contains("Anna", md);
        Assert.Contains("{md.supersededBy}: ADR-001", DocsExport.AdrMarkdown(p, p.Adrs[1], k => "{" + k + "}"));
        Assert.DoesNotContain("{md.alternatives}", md);   // empty sections are left out
    }

    [Fact]
    public void RunbookStepsAreNumbered()
    {
        var p = Make();
        var md = DocsExport.RunbookMarkdown(p, p.Runbooks[0], k => k);
        Assert.Contains("1. Check replica lag", md);
        Assert.Contains("3. Update the DNS", md);
        Assert.Contains("md.rollback", md);
    }

    [Fact]
    public void SpecTableKeepsPipesAndLinksTasks()
    {
        var p = Make();
        var md = DocsExport.SpecMarkdown(p, p.Specs[0], k => k);
        Assert.Contains("List items / paged", md);
        Assert.Contains("Build API", md);
        Assert.Equal(1, p.Specs[0].DoneCount);
        Assert.Contains("# Docs", DocsExport.AllMarkdown(p, k => k));
    }

    [Fact]
    public void AlertsFlagStaleRunbooksAndUntracedRequirements()
    {
        var p = Make();
        p.StatusDate = new DateTime(2026, 3, 2);
        var a = Health.Analyze(p);
        Assert.Contains(a, x => x.Code == "runbookStale");
        Assert.Contains(a, x => x.Code == "specUntraced" && (int)x.Args[0] == 1);
        p.Runbooks[0].LastReviewed = p.StatusDate;
        p.Specs[0].Requirements[1].TaskId = p.Tasks[0].Id;
        a = Health.Analyze(p);
        Assert.DoesNotContain(a, x => x.Code is "runbookStale" or "specUntraced");
    }

    [Fact]
    public void DocumentsSurviveTheFile()
    {
        var p = Make();
        var back = ProjectFile.FromJson(ProjectFile.ToJson(p));
        Assert.Equal(AdrStatus.Superseded, back.Adrs[1].Status);
        Assert.Equal(1, back.Adrs[1].SupersededBy);
        Assert.Equal(3, back.Runbooks[0].Steps.Count);
        Assert.Equal(RunbookSeverity.Critical, back.Runbooks[0].Severity);
        Assert.Equal(3, back.Specs[0].Requirements.Count);
        Assert.Equal(Priority.Could, back.Specs[0].Requirements[2].Priority);
    }
}

public class MsProjectXmlTests
{
    [Fact]
    public void ExportThenImportKeepsStructureLinksAndPeople()
    {
        var p = SampleProject.Create("Round trip", new DateTime(2026, 1, 5));
        var xml = MsProjectXml.Export(p);
        var q = MsProjectXml.Import(xml);
        Assert.Equal(p.Tasks.Count, q.Tasks.Count);
        Assert.Equal(p.Tasks.Select(t => t.Name), q.Tasks.Select(t => t.Name));
        Assert.Equal(p.Tasks.Select(t => t.OutlineLevel), q.Tasks.Select(t => t.OutlineLevel));
        Assert.Equal(p.Tasks.Sum(t => t.Predecessors.Count), q.Tasks.Sum(t => t.Predecessors.Count));
        Assert.Equal(p.Resources.Select(r => r.Name), q.Resources.Select(r => r.Name));
        Assert.Equal(p.Tasks.Sum(t => t.Assignments.Count), q.Tasks.Sum(t => t.Assignments.Count));
        Assert.Equal(p.Tasks.Max(t => t.Finish), q.Tasks.Max(t => t.Finish));
    }

    [Fact]
    public void ImportsTheLagAndTypeOfALink()
    {
        const string xml = """
<Project xmlns="http://schemas.microsoft.com/project"><Name>X</Name><StartDate>2026-03-02T08:00:00</StartDate><MinutesPerDay>480</MinutesPerDay>
<Tasks>
<Task><UID>0</UID><ID>0</ID><Name>X</Name><OutlineLevel>0</OutlineLevel><Summary>1</Summary></Task>
<Task><UID>1</UID><ID>1</ID><Name>A</Name><OutlineLevel>1</OutlineLevel><Duration>PT16H0M0S</Duration></Task>
<Task><UID>2</UID><ID>2</ID><Name>B</Name><OutlineLevel>1</OutlineLevel><Duration>PT8H0M0S</Duration>
 <PredecessorLink><PredecessorUID>1</PredecessorUID><Type>3</Type><LinkLag>4800</LinkLag><LagFormat>7</LagFormat></PredecessorLink></Task>
</Tasks></Project>
""";
        var p = MsProjectXml.Import(xml);
        Assert.Equal(2, p.Tasks.Count);
        Assert.Equal(2, p.Tasks[0].DurationDays);
        var d = Assert.Single(p.Tasks[1].Predecessors);
        Assert.Equal(DependencyType.StartToStart, d.Type);
        Assert.Equal(1, d.LagDays);
    }

    [Fact]
    public void RejectsOtherXml() => Assert.Throws<FormatException>(() => MsProjectXml.Import("<root/>"));
}
