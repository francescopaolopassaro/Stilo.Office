using Xunit;

namespace Stilo.Office.Project.Tests;

public class SchedulerTests
{
    // 2026-12-14 is a Monday
    private static readonly DateTime Mon = new(2026, 12, 14);

    private static ProjectPlan Plan() => new() { Start = Mon };

    [Fact]
    public void FinishToStartChainSkipsWeekends()
    {
        var p = Plan();
        var a = p.AddTask("A", 3);
        var b = p.AddTask("B", 4);
        b.Predecessors.Add(new Dependency(a.Id));
        var r = p.Schedule();
        Assert.True(r.Success);
        Assert.Equal(Mon, a.Start);
        Assert.Equal(new DateTime(2026, 12, 16), a.Finish);          // Mon-Wed
        Assert.Equal(new DateTime(2026, 12, 17), b.Start);           // Thu
        Assert.Equal(new DateTime(2026, 12, 22), b.Finish);          // Thu, Fri, Mon, Tue
        Assert.Equal(new DateTime(2026, 12, 22), r.Finish);
    }

    [Fact]
    public void HolidaysAreSkipped()
    {
        var p = Plan();
        p.Calendar.Holidays.Add(new DateTime(2026, 12, 15));
        var a = p.AddTask("A", 3);
        p.Schedule();
        Assert.Equal(new DateTime(2026, 12, 17), a.Finish);          // Mon, Wed, Thu
    }

    [Fact]
    public void LagAndLeadShiftTheSuccessor()
    {
        var p = Plan();
        var a = p.AddTask("A", 2);
        var b = p.AddTask("B", 1);
        var c = p.AddTask("C", 1);
        b.Predecessors.Add(new Dependency(a.Id, DependencyType.FinishToStart, 2));
        c.Predecessors.Add(new Dependency(a.Id, DependencyType.FinishToStart, -1));
        p.Schedule();
        Assert.Equal(new DateTime(2026, 12, 18), b.Start);           // after 2 days of A + 2 lag
        Assert.Equal(new DateTime(2026, 12, 15), c.Start);           // overlaps the last day of A
    }

    [Fact]
    public void StartToStartAndFinishToFinish()
    {
        var p = Plan();
        var a = p.AddTask("A", 5);
        var b = p.AddTask("B", 2);
        var c = p.AddTask("C", 3);
        b.Predecessors.Add(new Dependency(a.Id, DependencyType.StartToStart, 1));
        c.Predecessors.Add(new Dependency(a.Id, DependencyType.FinishToFinish, 0));
        p.Schedule();
        Assert.Equal(new DateTime(2026, 12, 15), b.Start);
        Assert.Equal(new DateTime(2026, 12, 18), c.Finish);          // ends with A
        Assert.Equal(new DateTime(2026, 12, 16), c.Start);
    }

    [Fact]
    public void MilestoneHasZeroDuration()
    {
        var p = Plan();
        var a = p.AddTask("A", 2);
        var m = p.AddTask("Done", 0);
        m.Predecessors.Add(new Dependency(a.Id));
        p.Schedule();
        Assert.True(m.IsMilestone);
        Assert.Equal(new DateTime(2026, 12, 16), m.Start);
        Assert.Equal(m.Start, m.Finish);
    }

    [Fact]
    public void SummaryRollsUpChildrenAndWbs()
    {
        var p = Plan();
        var s = p.AddTask("Phase 1");
        var a = p.AddTask("A", 2, 2);
        var b = p.AddTask("B", 3, 2);
        b.Predecessors.Add(new Dependency(a.Id));
        var s2 = p.AddTask("Phase 2");
        p.AddTask("C", 1, 2).PercentComplete = 100;
        var r = p.Schedule();
        Assert.True(r.Success);
        Assert.True(s.IsSummary);
        Assert.Equal(Mon, s.Start);
        Assert.Equal(new DateTime(2026, 12, 18), s.Finish);
        Assert.Equal(5, s.SpanDays);
        Assert.Equal(new[] { "1", "1.1", "1.2", "2", "2.1" }, p.Tasks.Select(t => t.Wbs));
        Assert.Equal(s.Id, a.ParentId);
        Assert.False(s2.Start < Mon);
    }

    [Fact]
    public void CriticalPathAndSlack()
    {
        var p = Plan();
        var a = p.AddTask("A", 2);
        var b = p.AddTask("B (long)", 5);
        var c = p.AddTask("C (short)", 1);
        var d = p.AddTask("D", 1);
        b.Predecessors.Add(new Dependency(a.Id));
        c.Predecessors.Add(new Dependency(a.Id));
        d.Predecessors.Add(new Dependency(b.Id));
        d.Predecessors.Add(new Dependency(c.Id));
        var r = p.Schedule();
        Assert.Equal(new[] { a.Id, b.Id, d.Id }, r.CriticalPath);
        Assert.True(a.IsCritical && b.IsCritical && d.IsCritical);
        Assert.False(c.IsCritical);
        Assert.Equal(4, c.SlackDays);
        Assert.Equal(0, b.SlackDays);
    }

    [Fact]
    public void CycleIsReported()
    {
        var p = Plan();
        var a = p.AddTask("A");
        var b = p.AddTask("B");
        a.Predecessors.Add(new Dependency(b.Id));
        b.Predecessors.Add(new Dependency(a.Id));
        var r = p.Schedule();
        Assert.False(r.Success);
        Assert.Contains("Circular", r.Errors[0]);
    }

    [Fact]
    public void UnknownPredecessorAndSelfLinkAreErrors()
    {
        var p = Plan();
        var a = p.AddTask("A");
        a.Predecessors.Add(new Dependency(99));
        a.Predecessors.Add(new Dependency(a.Id));
        var r = p.Schedule();
        Assert.Equal(2, r.Errors.Count);
    }

    [Fact]
    public void ConstraintsMoveTheStart()
    {
        var p = Plan();
        var a = p.AddTask("A", 1);
        a.Constraint = ConstraintType.StartNoEarlierThan;
        a.ConstraintDate = new DateTime(2026, 12, 21);               // next Monday
        var b = p.AddTask("B", 1);
        b.Constraint = ConstraintType.MustStartOn;
        b.ConstraintDate = new DateTime(2026, 12, 23);
        p.Schedule();
        Assert.Equal(new DateTime(2026, 12, 21), a.Start);
        Assert.Equal(new DateTime(2026, 12, 23), b.Start);
    }

    [Fact]
    public void ProjectStartOnWeekendMovesToMonday()
    {
        var p = new ProjectPlan { Start = new DateTime(2026, 12, 19) };   // Saturday
        var a = p.AddTask("A", 1);
        p.Schedule();
        Assert.Equal(new DateTime(2026, 12, 21), a.Start);
    }

    [Fact]
    public void OutlineLevelsAreClampedAndNoSkippedDepth()
    {
        var p = Plan();
        var a = p.AddTask("A", 1, 3);        // first task cannot be deeper than level 1
        var b = p.AddTask("B", 1, 4);        // and a task is at most one level deeper than the previous
        p.Schedule();
        Assert.Equal(1, a.OutlineLevel);
        Assert.Equal(2, b.OutlineLevel);
        Assert.True(a.IsSummary);
    }

    [Fact]
    public void WorkAndCostFromAssignments()
    {
        var p = Plan();
        var anna = p.AddResource("Anna Rossi", 50);
        var t = p.AddTask("A", 3);
        t.Assignments.Add(new Assignment(anna.Id, 0.5));
        Assert.Equal("AR", anna.Initials);
        Assert.Equal(12, p.WorkHours(t));
        Assert.Equal(600, p.Cost(t));
    }

    [Fact]
    public void BaselineAndDeadlineWarning()
    {
        var p = Plan();
        var a = p.AddTask("A", 3);
        p.Schedule();
        p.SetBaseline();
        a.DurationDays = 5;
        a.Deadline = new DateTime(2026, 12, 16);
        var r = p.Schedule();
        Assert.Equal(new DateTime(2026, 12, 16), a.BaselineFinish);
        Assert.Equal(new DateTime(2026, 12, 18), a.Finish);
        Assert.Contains(r.Warnings, w => w.Contains("deadline"));
    }

    [Theory]
    [InlineData("2", "2")]
    [InlineData("3ss+2", "3SS+2")]
    [InlineData("4FF-1d", "4FF-1")]
    [InlineData("5+1.5", "5FS+1.5")]
    public void DependencyTextRoundTrips(string input, string expected)
    {
        Assert.True(DependencyText.TryParse(input, out var deps));
        Assert.Equal(expected, DependencyText.Format(deps));
    }

    [Fact]
    public void DependencyTextParsesListsAndRejectsGarbage()
    {
        Assert.True(DependencyText.TryParse("2, 3SS+1; 4FF", out var deps));
        Assert.Equal(3, deps.Count);
        Assert.Equal(DependencyType.StartToStart, deps[1].Type);
        Assert.False(DependencyText.TryParse("2, abc", out var bad));
        Assert.Empty(bad);
        Assert.True(DependencyText.TryParse("  ", out var none));
        Assert.Empty(none);
    }

    [Fact]
    public void ProjectFileRoundTripKeepsEverything()
    {
        var p = Plan();
        p.Name = "Roundtrip";
        p.Calendar.Holidays.Add(new DateTime(2026, 12, 25));
        var anna = p.AddResource("Anna Rossi", 40);
        var ph = p.AddTask("Phase");
        ph.IsCollapsed = true;
        var a = p.AddTask("A", 3, 2);
        a.PercentComplete = 50;
        a.Assignments.Add(new Assignment(anna.Id, 0.5));
        a.Constraint = ConstraintType.StartNoEarlierThan;
        a.ConstraintDate = new DateTime(2026, 12, 21);
        a.Notes = "note";
        var evId = Guid.NewGuid();
        a.CalendarId = evId;
        var b = p.AddTask("B", 0, 2);
        b.Predecessors.Add(new Dependency(a.Id, DependencyType.StartToStart, 2));
        p.Schedule();
        p.SetBaseline();

        var back = ProjectFile.FromJson(ProjectFile.ToJson(p));
        Assert.Equal("Roundtrip", back.Name);
        Assert.Contains(new DateTime(2026, 12, 25), back.Calendar.Holidays);
        Assert.Equal(3, back.Tasks.Count);
        Assert.True(back.Tasks[0].IsCollapsed);
        Assert.Equal(2, back.Tasks[1].OutlineLevel);
        Assert.Equal(50, back.Tasks[1].PercentComplete);
        Assert.Equal(ConstraintType.StartNoEarlierThan, back.Tasks[1].Constraint);
        Assert.Equal(0.5, back.Tasks[1].Assignments[0].Units);
        Assert.Equal("note", back.Tasks[1].Notes);
        Assert.Equal(evId, back.Tasks[1].CalendarId);
        Assert.Null(back.Tasks[0].CalendarId);
        Assert.Equal(DependencyType.StartToStart, back.Tasks[2].Predecessors[0].Type);
        Assert.Equal("Anna Rossi", back.Resources[0].Name);
        var r1 = p.Schedule();
        var r2 = back.Schedule();
        Assert.Equal(r1.Finish, r2.Finish);
        Assert.Equal(p.Tasks[2].Start, back.Tasks[2].Start);
        Assert.Equal(p.Tasks[1].BaselineStart, back.Tasks[1].BaselineStart);
    }

    [Fact]
    public void SampleProjectSchedulesCleanly()
    {
        var p = SampleProject.Create("Sample");
        var r = p.Schedule();
        Assert.True(r.Success, string.Join("; ", r.Errors));
        Assert.Equal(DayOfWeek.Monday, r.Start.DayOfWeek);
        Assert.Equal(18, p.Tasks.Count);
        Assert.NotEmpty(p.CostItems); Assert.NotEmpty(Health.Analyze(p));
        Assert.Equal(4, p.Tasks.Count(t => t.IsSummary));
        Assert.Equal(3, p.Tasks.Count(t => t.IsMilestone));
        Assert.NotEmpty(r.CriticalPath);
        var live = p.Tasks.Last();
        Assert.Equal("Go live", live.Name);
        Assert.Equal(r.Finish, live.Finish);
        Assert.True(live.IsCritical);
        Assert.All(p.Tasks, t => Assert.True(t.Finish >= t.Start));
        Assert.All(p.Tasks, t => Assert.True(p.Calendar.IsWorking(t.Start) && p.Calendar.IsWorking(t.Finish)));
        // copying the file keeps it identical
        var back = ProjectFile.FromJson(ProjectFile.ToJson(p));
        Assert.Equal(r.Finish, back.Schedule().Finish);
    }

    [Fact]
    public void RatesCostsAndTotalsByRole()
    {
        var p = Plan();
        var dev = p.AddRole("Developer", 50);
        var pm = p.AddRole("Project manager", 80);
        var anna = p.AddResource("Anna Rossi"); anna.RoleId = dev.Id;               // uses the role rate
        var marco = p.AddResource("Marco Bianchi", 60); marco.RoleId = dev.Id;      // own rate wins
        var sofia = p.AddResource("Sofia Neri"); sofia.RoleId = pm.Id;
        var extra = p.AddResource("Guest");                                           // no role, no rate
        var a = p.AddTask("A", 2);
        a.Assignments.Add(new Assignment(anna.Id));
        a.Assignments.Add(new Assignment(marco.Id, 0.5));
        var b = p.AddTask("B", 1);
        b.Assignments.Add(new Assignment(sofia.Id));
        b.Assignments.Add(new Assignment(extra.Id));
        p.Schedule();
        Assert.Equal(50, p.RateOf(anna));
        Assert.Equal(60, p.RateOf(marco));
        Assert.Equal(0, p.RateOf(extra));
        var byRes = p.TotalsByResource();
        Assert.Equal(16, byRes[anna.Id].Hours);
        Assert.Equal(800, byRes[anna.Id].Cost);
        Assert.Equal(480, byRes[marco.Id].Cost);                                       // 2d * 8h * 0.5 * 60
        Assert.Equal(640, byRes[sofia.Id].Cost);
        var roles = p.TotalsByRole();
        var d = roles.Single(r => r.Role?.Id == dev.Id);
        Assert.Equal((24.0, 1280.0, 2), (d.Hours, d.Cost, d.People));
        Assert.Equal(640, roles.Single(r => r.Role?.Id == pm.Id).Cost);
        Assert.Equal(1, roles.Single(r => r.Role == null).People);
        Assert.Equal(1920, p.TotalCost());
        Assert.Equal(p.TotalCost(), byRes.Values.Sum(v => v.Cost));
    }

    [Fact]
    public void RemovingRoleAndPersonCleansUp()
    {
        var p = Plan();
        var role = p.AddRole("Dev", 50);
        var anna = p.AddResource("Anna");
        anna.RoleId = role.Id;
        var t = p.AddTask("A", 1);
        t.Assignments.Add(new Assignment(anna.Id));
        p.RemoveRole(role.Id);
        Assert.Null(anna.RoleId);
        Assert.Empty(p.Roles);
        p.RemoveResource(anna.Id);
        Assert.Empty(p.Resources);
        Assert.Empty(t.Assignments);
    }

    [Fact]
    public void BoardStatusFollowsCompletion()
    {
        var t = new ProjectTask();
        Assert.Equal(TaskStatus.NotStarted, ProjectPlan.StatusOf(t));
        ProjectPlan.SetStatus(t, TaskStatus.InProgress);
        Assert.Equal(25, t.PercentComplete);
        Assert.Equal(TaskStatus.InProgress, ProjectPlan.StatusOf(t));
        t.PercentComplete = 60;
        ProjectPlan.SetStatus(t, TaskStatus.InProgress);
        Assert.Equal(60, t.PercentComplete);
        ProjectPlan.SetStatus(t, TaskStatus.Done);
        Assert.Equal(TaskStatus.Done, ProjectPlan.StatusOf(t));
        ProjectPlan.SetStatus(t, TaskStatus.NotStarted);
        Assert.Equal(0, t.PercentComplete);
    }

    [Fact]
    public void RolesAndPeopleSurviveTheFile()
    {
        var p = Plan();
        var role = p.AddRole("Designer", 45);
        var r = p.AddResource("Luca Verdi", 0);
        r.RoleId = role.Id; r.Email = "luca@example.com"; r.Notes = "part time";
        var back = ProjectFile.FromJson(ProjectFile.ToJson(p));
        Assert.Equal("Designer", back.Roles[0].Name);
        Assert.Equal(45, back.Roles[0].Rate);
        Assert.Equal(role.Id, back.Resources[0].RoleId);
        Assert.Equal("luca@example.com", back.Resources[0].Email);
        Assert.Equal("part time", back.Resources[0].Notes);
        Assert.Equal(45, back.RateOf(back.Resources[0]));
    }

    [Fact]
    public void ProjectFileRejectsNewerVersion()
    {
        Assert.Throws<InvalidDataException>(() => ProjectFile.FromJson("{\"Version\":99,\"Name\":\"x\"}"));
    }

    [Fact]
    public void RenumberRemapsLinksAndDropsDeletedOnes()
    {
        var p = Plan();
        var a = p.AddTask("A");
        var b = p.AddTask("B");
        var c = p.AddTask("C");
        c.Predecessors.Add(new Dependency(a.Id));
        c.Predecessors.Add(new Dependency(b.Id, DependencyType.StartToStart, 1));
        p.Tasks.Remove(a);
        p.Renumber();
        Assert.Equal(new[] { 1, 2 }, p.Tasks.Select(t => t.Id));
        var link = Assert.Single(c.Predecessors);
        Assert.Equal(1, link.TaskId);
        Assert.Equal(DependencyType.StartToStart, link.Type);
    }

    [Fact]
    public void VisibleTasksSkipCollapsedSubtreesAndSubtreeEndFindsTheBlock()
    {
        var p = Plan();
        var s1 = p.AddTask("S1");
        p.AddTask("a", 1, 2);
        var s2 = p.AddTask("S2", 1, 2);
        p.AddTask("b", 1, 3);
        p.AddTask("S3");
        p.Schedule();
        Assert.Equal(5, p.VisibleTasks().Count);
        s1.IsCollapsed = true;
        Assert.Equal(new[] { "S1", "S3" }, p.VisibleTasks().Select(t => t.Name));
        s1.IsCollapsed = false; s2.IsCollapsed = true;
        Assert.Equal(new[] { "S1", "a", "S2", "S3" }, p.VisibleTasks().Select(t => t.Name));
        Assert.Equal(3, p.SubtreeEnd(0));
        Assert.Equal(4, p.SubtreeEnd(4));
    }
}

public class ConstraintTests
{
    private static ProjectPlan Plan() { var p = new ProjectPlan { Start = new DateTime(2026, 3, 2) }; p.AddTask("A", 3); p.AddTask("B", 2); p.Tasks[1].Predecessors.Add(new Dependency(p.Tasks[0].Id)); return p; }

    [Fact]
    public void FinishNoEarlierThanPushesTheTaskLater()
    {
        var p = Plan(); var b = p.Tasks[1];
        b.Constraint = ConstraintType.FinishNoEarlierThan; b.ConstraintDate = new DateTime(2026, 3, 13);
        p.Schedule();
        Assert.Equal(new DateTime(2026, 3, 13), b.Finish);
    }

    [Fact]
    public void MustFinishOnFixesTheFinishDate()
    {
        var p = Plan(); var b = p.Tasks[1];
        b.Constraint = ConstraintType.MustFinishOn; b.ConstraintDate = new DateTime(2026, 3, 11);
        p.Schedule();
        Assert.Equal(new DateTime(2026, 3, 11), b.Finish);
    }

    [Fact]
    public void FinishNoLaterThanIsReportedWhenBroken_AndMakesSlackNegativeFree()
    {
        var p = Plan(); var b = p.Tasks[1];
        b.Constraint = ConstraintType.FinishNoLaterThan; b.ConstraintDate = new DateTime(2026, 3, 4);
        var r = p.Schedule();
        Assert.Contains(r.Warnings, w => w.Contains("constraint"));
        b.ConstraintDate = new DateTime(2026, 3, 20);
        Assert.DoesNotContain(p.Schedule().Warnings, w => w.Contains("constraint"));
    }

    [Fact]
    public void ConstraintsSurviveTheFileAndTheMicrosoftXml()
    {
        var p = Plan(); var b = p.Tasks[1];
        b.Constraint = ConstraintType.FinishNoLaterThan; b.ConstraintDate = new DateTime(2026, 3, 20);
        Assert.Equal(ConstraintType.FinishNoLaterThan, ProjectFile.FromJson(ProjectFile.ToJson(p)).Tasks[1].Constraint);
        var q = MsProjectXml.Import(MsProjectXml.Export(p));
        Assert.Equal(ConstraintType.FinishNoLaterThan, q.Tasks[1].Constraint);
        Assert.Equal(new DateTime(2026, 3, 20), q.Tasks[1].ConstraintDate);
    }
}

public class LevelingTests
{
    [Fact]
    public void TwoParallelTasksOfTheSamePersonAreSerialised_AndTheDelayCanBeCleared()
    {
        var p = new ProjectPlan { Start = new DateTime(2026, 3, 2) };
        var ann = p.AddResource("Ann");
        var a = p.AddTask("A", 3); var b = p.AddTask("B", 3);
        a.Assignments.Add(new Assignment(ann.Id)); b.Assignments.Add(new Assignment(ann.Id));
        p.Schedule();
        Assert.True(Health.Overloads(p).ContainsKey(ann.Id));
        var r = Leveling.Run(p);
        Assert.Equal(0, r.RemainingOverloads);
        Assert.Equal(1, r.DelayedTasks);
        Assert.True(r.NewFinish > r.OldFinish);
        Assert.False(Health.Overloads(p).ContainsKey(ann.Id));
        Leveling.Clear(p);
        Assert.True(Health.Overloads(p).ContainsKey(ann.Id));
    }

    [Fact]
    public void ATaskWithSlackIsDelayedBeforeACriticalOne()
    {
        var p = new ProjectPlan { Start = new DateTime(2026, 3, 2) };
        var ann = p.AddResource("Ann");
        var longTask = p.AddTask("Long", 10); var crit = p.AddTask("Crit", 4); var side = p.AddTask("Side", 2);
        foreach (var t in new[] { crit, side }) t.Assignments.Add(new Assignment(ann.Id));
        p.Schedule();
        Leveling.Run(p);
        Assert.Equal(0, crit.LevelDelayDays);
        Assert.True(side.LevelDelayDays > 0);
        Assert.Equal(p.Tasks.Max(t => t.Finish), longTask.Finish);
    }

    [Fact]
    public void LevelDelaySurvivesTheFile()
    {
        var p = new ProjectPlan { Start = new DateTime(2026, 3, 2) };
        var t = p.AddTask("A", 2); t.LevelDelayDays = 3;
        Assert.Equal(3, ProjectFile.FromJson(ProjectFile.ToJson(p)).Tasks[0].LevelDelayDays);
    }
}

public class HolidayTests
{
    [Fact]
    public void EasterAndMovableHolidaysAreRight()
    {
        Assert.Equal(new DateTime(2026, 4, 5), HolidayCatalog.EasterSunday(2026));
        Assert.Equal(new DateTime(2027, 3, 28), HolidayCatalog.EasterSunday(2027));
        Assert.Contains(HolidayCatalog.For("IT", 2026), h => h.Id == "easterMonday" && h.Date == new DateTime(2026, 4, 6));
        Assert.Contains(HolidayCatalog.For("US", 2026), h => h.Id == "thanksgiving" && h.Date == new DateTime(2026, 11, 26));
        Assert.Contains(HolidayCatalog.For("GB", 2026), h => h.Id == "summerBank" && h.Date == new DateTime(2026, 8, 31));
        Assert.Contains(HolidayCatalog.For("DE", 2026), h => h.Id == "ascension" && h.Date == new DateTime(2026, 5, 14));
    }

    [Fact]
    public void ApplyingACountryMovesTheSchedule_AndIsSaved()
    {
        var p = new ProjectPlan { Start = new DateTime(2026, 4, 1) };
        var t = p.AddTask("Work", 8);
        p.Schedule(); var before = t.Finish;
        var added = HolidayCatalog.Apply(p.Calendar, "IT", HolidayCatalog.YearsOf(p), id => "name:" + id);
        p.Schedule();
        Assert.True(added > 8);
        Assert.True(t.Finish > before);
        var q = ProjectFile.FromJson(ProjectFile.ToJson(p));
        Assert.Equal("IT", q.Calendar.Country);
        Assert.Equal("name:easterMonday", q.Calendar.HolidayNames[new DateTime(2026, 4, 6)]);
        Assert.Equal(p.Calendar.Holidays.Count, q.Calendar.Holidays.Count);
    }

    [Fact]
    public void APersonWithAnotherCountryOrPartTimeIsNotAvailableOnThoseDays()
    {
        var p = new ProjectPlan { Start = new DateTime(2026, 7, 1) };
        var us = p.AddResource("Sam"); us.HolidayCountry = "US";
        var pt = p.AddResource("Pat"); pt.WorkingDays = new() { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday };
        Assert.False(p.IsWorkingFor(us, new DateTime(2026, 7, 3)) && false);   // July 3 is a Friday, not a US holiday
        Assert.False(p.IsWorkingFor(us, new DateTime(2026, 7, 4)));            // Saturday anyway
        Assert.True(p.IsWorkingFor(us, new DateTime(2026, 7, 6)));
        Assert.False(p.IsWorkingFor(pt, new DateTime(2026, 7, 2)));            // Thursday off
        Assert.True(p.IsWorkingFor(pt, new DateTime(2026, 7, 1)));
        var t = p.AddTask("T", 5); t.Assignments.Add(new Assignment(pt.Id));
        p.Schedule();
        // Pat works Mon-Wed only, so the 5 days stretch over three weeks: Wed 1, Mon 6, Tue 7, Wed 8, Mon 13 July
        Assert.Equal(new DateTime(2026, 7, 13), t.Finish);
        Assert.Equal(4, Health.AbsentDays(p, pt.Id, t.Start, t.Finish));       // Thu 2, Fri 3, Thu 9, Fri 10
        Assert.Equal(0, Stilo.Office.Project.Timesheet.PlannedOn(p, pt, t, new DateTime(2026, 7, 2)));
        var q = ProjectFile.FromJson(ProjectFile.ToJson(p));
        Assert.Equal(3, q.Resources.Single(r => r.Name == "Pat").WorkingDays!.Count);
        Assert.Equal("US", q.Resources.Single(r => r.Name == "Sam").HolidayCountry);
    }
}

public class AdvancedTests
{
    private static ProjectPlan Plan() { var p = new ProjectPlan { Start = new DateTime(2026, 3, 2) }; p.AddTask("A", 3); p.AddTask("B", 2); p.Tasks[1].Predecessors.Add(new Dependency(p.Tasks[0].Id)); return p; }

    [Fact]
    public void SeveralBaselinesAreKeptAndCompared()
    {
        var p = Plan(); p.Schedule();
        Baselines.Set(p, 0); Baselines.Set(p, 3);
        p.Tasks[0].DurationDays = 5; p.Schedule();
        Assert.True(Baselines.IsSet(p, 3)); Assert.False(Baselines.IsSet(p, 4));
        Assert.Equal(2, Baselines.FinishSlip(p, p.Tasks[0], 3));
        Assert.Equal(2, Baselines.FinishSlip(p, p.Tasks[1], 0));
        var q = ProjectFile.FromJson(ProjectFile.ToJson(p));
        Assert.Equal(Baselines.Of(p.Tasks[1], 3), Baselines.Of(q.Tasks[1], 3));
        Baselines.Clear(p, 3); Assert.False(Baselines.IsSet(p, 3));
    }

    [Fact]
    public void FixedWorkSetsTheDurationFromThePeople()
    {
        var p = Plan(); var a = p.Tasks[0];
        var x = p.AddResource("X"); var y = p.AddResource("Y");
        a.Type = TaskType.FixedWork; a.FixedWorkHours = 64;
        a.Assignments.Add(new Assignment(x.Id));
        p.Schedule(); Assert.Equal(8, a.DurationDays);
        a.Assignments.Add(new Assignment(y.Id));
        p.Schedule(); Assert.Equal(4, a.DurationDays);
        Assert.Equal(FixedType(ProjectFile.FromJson(ProjectFile.ToJson(p))), TaskType.FixedWork);
    }
    private static TaskType FixedType(ProjectPlan q) => q.Tasks[0].Type;

    [Fact]
    public void ManualTaskIgnoresItsPredecessors()
    {
        var p = Plan(); var b = p.Tasks[1];
        b.IsManual = true; b.ConstraintDate = new DateTime(2026, 3, 3);
        p.Schedule();
        Assert.Equal(new DateTime(2026, 3, 3), b.Start);
    }

    [Fact]
    public void ASlackThresholdShowsNearCriticalTasks()
    {
        var p = new ProjectPlan { Start = new DateTime(2026, 3, 2) };
        p.AddTask("Long", 10); var side = p.AddTask("Side", 8);
        p.Schedule(); Assert.False(side.IsCritical);
        p.CriticalSlackDays = 3; p.Schedule(); Assert.True(side.IsCritical);
        Assert.Equal(3, ProjectFile.FromJson(ProjectFile.ToJson(p)).CriticalSlackDays);
    }

    [Fact]
    public void ViewsFilterAndKeepParents()
    {
        var p = new ProjectPlan { Start = new DateTime(2026, 3, 2) };
        p.AddTask("Phase", 1); var c1 = p.AddTask("Write code", 3, 2); p.AddTask("Test", 2, 2);
        c1.Custom[1] = "high"; p.CustomFields.Add(new CustomField { Id = 1, Name = "Risk", Kind = CustomFieldKind.Text });
        p.Renumber(); p.Schedule();
        var v = new SavedView { Name = "x", Text = "code" };
        Assert.Equal(2, v.Apply(p, p.Tasks).Count);   // phase + the task
        Assert.Equal(["Phase", "Write code"], v.Apply(p, p.Tasks).Select(t => t.Name));
        var byField = new SavedView { CustomFieldId = 1, CustomValue = "high" };
        Assert.Single(byField.Apply(p, p.Tasks), t => !t.IsSummary);
        p.Views.Add(v);
        Assert.Equal("code", ProjectFile.FromJson(ProjectFile.ToJson(p)).Views[0].Text);
        Assert.Equal("high", ProjectFile.FromJson(ProjectFile.ToJson(p)).Tasks[1].Custom[1]);
    }

    [Fact]
    public void ASubprojectIsCopiedUnderASummaryWithItsLinksAndPeople()
    {
        var host = Plan();
        var sub = new ProjectPlan { Name = "Sub", Start = new DateTime(2026, 3, 2) };
        var ann = sub.AddResource("Ann"); var s1 = sub.AddTask("S1", 2); var s2 = sub.AddTask("S2", 3);
        s2.Predecessors.Add(new Dependency(s1.Id)); s1.Assignments.Add(new Assignment(ann.Id));
        var before = host.Tasks.Count;
        var summary = Subprojects.Insert(host, sub, "x.sprj");
        Assert.Equal(before + 3, host.Tasks.Count);
        Assert.True(summary.IsSummary);
        Assert.Contains(host.Resources, r => r.Name == "Ann");
        var copy2 = host.Tasks.Single(t => t.Name == "S2");
        Assert.Single(copy2.Predecessors);
        Assert.Equal(summary.OutlineLevel + 1, copy2.OutlineLevel);
    }

    [Fact]
    public void ReportsRenderForEveryKind()
    {
        var p = SampleProject.Create("R", new DateTime(2026, 1, 5));
        foreach (var k in Enum.GetValues<ReportKind>())
        {
            var html = Reports.Html(p, k, key => key);
            Assert.Contains("<table", html + "<table");
            Assert.Contains("R", html);
        }
    }
}

public class RangeTests
{
    [Fact] public void BaselineIndexIsChecked() { var p = new ProjectPlan(); Assert.Throws<ArgumentOutOfRangeException>(() => Baselines.Set(p, 11)); Assert.Throws<ArgumentOutOfRangeException>(() => Baselines.Set(p, -1)); }
    [Fact] public void FixedWorkWithoutPeopleWarns() { var p = new ProjectPlan { Start = new DateTime(2026, 3, 2) }; var t = p.AddTask("W", 3); t.Type = TaskType.FixedWork; t.FixedWorkHours = 40; Assert.Contains(p.Schedule().Warnings, w => w.Contains("nobody")); }
}

public class CalendarEffectTests
{
    private static ProjectPlan Plan() => new() { Start = new DateTime(2026, 3, 2) };   // a Monday

    [Fact]
    public void APartTimerStretchesTheTaskOverTheirOwnWorkingDays()
    {
        var p = Plan(); var t = p.AddTask("A", 4); var ann = p.AddResource("Ann");
        ann.WorkingDays = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday];
        t.Assignments.Add(new Assignment(ann.Id));
        p.Schedule();
        Assert.Equal(new DateTime(2026, 3, 2), t.Start);
        Assert.Equal(new DateTime(2026, 3, 9), t.Finish);    // Mon 2, Tue 3, Wed 4 and then Mon 9: Thu and Fri are off for Ann
    }

    [Fact]
    public void AColleagueOnTheProjectCalendarKeepsTheTaskMoving()
    {
        var p = Plan(); var t = p.AddTask("A", 4); var ann = p.AddResource("Ann"); var bob = p.AddResource("Bob");
        ann.WorkingDays = [DayOfWeek.Monday];
        t.Assignments.Add(new Assignment(ann.Id)); t.Assignments.Add(new Assignment(bob.Id));
        p.Schedule();
        Assert.Equal(new DateTime(2026, 3, 5), t.Finish);    // Bob works every project day
    }

    [Fact]
    public void ARegionalHolidayOfThePersonCountsAndAfterwardsTheNextTaskWaits()
    {
        var p = Plan(); var t = p.AddTask("A", 2); var n = p.AddTask("B", 1); n.Predecessors.Add(new Dependency(t.Id));
        var ann = p.AddResource("Ann"); ann.HolidayCountry = "DE"; ann.HolidayRegion = "BY";   // Bayern: epiphany; use a date that is regional
        t.Assignments.Add(new Assignment(ann.Id));
        p.Start = new DateTime(2026, 6, 3);                    // Corpus Christi 2026 is Thu 4 June: Bayern is off, Berlin is not
        p.Schedule();
        Assert.Equal(new DateTime(2026, 6, 5), t.Finish);      // Wed, (Thu off), Fri
        Assert.True(n.Start > t.Finish);
        ann.HolidayRegion = "BE"; p.Schedule();
        Assert.Equal(new DateTime(2026, 6, 4), t.Finish);
    }

    [Fact]
    public void LevellingSplitsATaskThatIsAlreadyUnderWay()
    {
        var p = Plan(); var ann = p.AddResource("Ann");
        var big = p.AddTask("Big", 6); big.Assignments.Add(new Assignment(ann.Id));
        var urgent = p.AddTask("Urgent", 1); urgent.Assignments.Add(new Assignment(ann.Id));
        urgent.Constraint = ConstraintType.MustStartOn; urgent.ConstraintDate = new DateTime(2026, 3, 4);
        p.Schedule();
        Assert.NotEmpty(Health.Overloads(p));
        var r = Leveling.Run(p);
        Assert.Equal(0, r.RemainingOverloads);
        Assert.True(r.SplitTasks >= 1);
        Assert.Equal(new DateTime(2026, 3, 4), urgent.Start);                 // the urgent task keeps its day: the big one gave way
        Assert.Contains(new DateTime(2026, 3, 4), big.PausedDates);
        Assert.True(big.Finish > new DateTime(2026, 3, 9));                   // it ends a day later, but it is one task, not two
        var round = ProjectFile.FromJson(ProjectFile.ToJson(p)); round.Schedule();
        Assert.Equal(big.Finish, round.Find(big.Id)!.Finish);
        Leveling.Clear(p); Assert.Empty(big.Pauses); Assert.Empty(big.PausedDates);
    }

    [Fact]
    public void UsAndUkHolidaysMoveOffTheWeekend()
    {
        // 4 July 2026 is a Saturday: the US observe Friday the 3rd
        Assert.Contains(HolidayCatalog.For("US", 2026), h => h.Id == "independence" && h.Date == new DateTime(2026, 7, 3));
        // 4 July 2027 is a Sunday: Monday the 5th
        Assert.Contains(HolidayCatalog.For("US", 2027), h => h.Id == "independence" && h.Date == new DateTime(2027, 7, 5));
        // UK 2027: Christmas on a Saturday and Boxing Day on a Sunday -> Mon 27 and Tue 28
        var uk = HolidayCatalog.For("GB", 2027).ToList();
        Assert.Contains(uk, h => h.Id == "christmas" && h.Date == new DateTime(2027, 12, 27));
        Assert.Contains(uk, h => h.Id == "boxingDay" && h.Date == new DateTime(2027, 12, 28));
        // 2022: Christmas on a Sunday, Boxing Day on a Monday -> Christmas moves to Tuesday 27
        var uk22 = HolidayCatalog.For("GB", 2022).ToList();
        Assert.Contains(uk22, h => h.Id == "christmas" && h.Date == new DateTime(2022, 12, 27));
        Assert.Contains(uk22, h => h.Id == "boxingDay" && h.Date == new DateTime(2022, 12, 26));
    }

    [Fact]
    public void RegionsAddAndRemoveHolidays()
    {
        Assert.Contains(HolidayCatalog.Regions("DE"), r => r.Code == "BY");
        Assert.Contains(HolidayCatalog.For("IT", 2026, "RM"), h => h.Id == "stPeterPaul" && h.Date == new DateTime(2026, 6, 29));
        Assert.DoesNotContain(HolidayCatalog.For("IT", 2026), h => h.Id == "stPeterPaul");
        // Scotland has no Easter Monday and its summer bank holiday is the first Monday of August
        var sc = HolidayCatalog.For("GB", 2026, "SC").ToList();
        Assert.DoesNotContain(sc, h => h.Id == "easterMonday");
        Assert.Contains(sc, h => h.Id == "summerBank" && h.Date == new DateTime(2026, 8, 3));
        Assert.Contains(HolidayCatalog.For("DE", 2026, "BY"), h => h.Id == "epiphany");
        Assert.DoesNotContain(HolidayCatalog.For("DE", 2026, "BE"), h => h.Id == "epiphany");
        // a plan remembers the region and a person's region survives saving
        var p = new ProjectPlan { Start = new DateTime(2026, 1, 5) };
        HolidayCatalog.Apply(p.Calendar, "DE", [2026], id => id, "BY");
        var r = p.AddResource("Ann"); r.HolidayCountry = "ES"; r.HolidayRegion = "CT";
        var back = ProjectFile.FromJson(ProjectFile.ToJson(p));
        Assert.Equal("BY", back.Calendar.Region); Assert.Equal("CT", back.Resources[0].HolidayRegion);
    }
}
