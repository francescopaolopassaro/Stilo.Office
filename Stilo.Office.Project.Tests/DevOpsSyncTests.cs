using Stilo.Office.DevOps.Sync;
using Stilo.Office.Project;
using Xunit;

namespace Stilo.Office.Project.Tests;

public class DevOpsSyncTests
{
    private sealed class FakeStore : IWorkItemStore
    {
        public List<RemoteItem> Items = new();
        public List<NewRemoteItem> Created = new();
        public List<(int Id, RemoteChanges Changes)> Updated = new();
        public Task<IReadOnlyList<RemoteItem>> LoadAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<RemoteItem>>(Items);
        public Task<RemoteItem> CreateAsync(NewRemoteItem item, CancellationToken ct = default)
        {
            Created.Add(item);
            var r = new RemoteItem { Id = 100 + Created.Count, Rev = 1, Title = item.Title, Category = item.Category, EstimateHours = item.EstimateHours, AssignedToName = null };
            Items.Add(r); return Task.FromResult(r);
        }
        public Task<RemoteItem> UpdateAsync(RemoteItem current, RemoteChanges changes, CancellationToken ct = default)
        {
            Updated.Add((current.Id, changes));
            current.Rev++; return Task.FromResult(current);
        }
    }

    private static ProjectPlan Plan()
    {
        var p = new ProjectPlan { Name = "T", Start = new DateTime(2026, 1, 5) };
        p.DevOps = new DevOpsLink { Organization = "https://dev.azure.com/x", Project = "P" };
        p.AddTask("Design", 3); p.AddTask("Build", 5);
        p.Schedule();
        return p;
    }

    [Fact]
    public void NewLocalTasksAreOfferedAndCreatedRemotely()
    {
        var p = Plan();
        var items = DevOpsSync.Compare(p, new List<RemoteItem>());
        Assert.Equal(2, items.Count(i => i.Kind == SyncKind.NewLocal));
        foreach (var i in items) i.Send = true;
        var store = new FakeStore();
        var r = DevOpsSync.SendAsync(p, items, store).GetAwaiter().GetResult();
        Assert.Equal(2, r.CreatedRemote);
        Assert.All(p.Tasks, t => Assert.NotNull(t.DevOpsId));
        // a second comparison finds nothing to do
        Assert.Empty(DevOpsSync.Compare(p, store.Items));
    }

    [Fact]
    public void NewRemoteItemsAreImportedUnderTheirParent()
    {
        var p = Plan();
        var remote = new List<RemoteItem>
        {
            new() { Id = 7, Rev = 1, Title = "Epic", Category = "inprogress" },
            new() { Id = 8, Rev = 1, Title = "Child", Category = "completed", ParentId = 7, EstimateHours = 16, AssignedToName = "Ann Lee", AssignedToUnique = "ann@x.com" },
        };
        var items = DevOpsSync.Compare(p, remote);
        Assert.Equal(2, items.Count(i => i.Kind == SyncKind.NewRemote && i.Receive));
        DevOpsSync.Receive(p, items, remote);
        var epic = p.Tasks.First(t => t.DevOpsId == 7); var child = p.Tasks.First(t => t.DevOpsId == 8);
        Assert.True(p.Tasks.IndexOf(child) == p.Tasks.IndexOf(epic) + 1);
        Assert.Equal(epic.OutlineLevel + 1, child.OutlineLevel);
        Assert.Equal(100, child.PercentComplete);
        Assert.Equal(2, child.DurationDays);
        Assert.Contains(p.Resources, r => r.Name == "Ann Lee" && r.Email == "ann@x.com");
    }

    [Fact]
    public void OnlyTheSideThatChangedIsOffered_AndBothChangedIsAConflict()
    {
        var p = Plan();
        var store = new FakeStore();
        var first = DevOpsSync.Compare(p, store.Items); foreach (var i in first) i.Send = true;
        DevOpsSync.SendAsync(p, first, store).GetAwaiter().GetResult();

        // remote renamed
        store.Items[0].Title = "Design v2"; store.Items[0].Rev++;
        var a = DevOpsSync.Compare(p, store.Items);
        var one = Assert.Single(a);
        Assert.Equal(SyncKind.Changed, one.Kind); Assert.True(one.CanReceive); Assert.False(one.CanSend);
        // both renamed
        p.Tasks[0].Name = "Design local";
        var b = Assert.Single(DevOpsSync.Compare(p, store.Items));
        Assert.Equal(SyncKind.Conflict, b.Kind);
        Assert.False(b.Receive);
    }

    [Fact]
    public void ReceivingAndSendingUpdateTheBaseSoNothingRemains()
    {
        var p = Plan();
        var store = new FakeStore();
        var first = DevOpsSync.Compare(p, store.Items); foreach (var i in first) i.Send = true;
        DevOpsSync.SendAsync(p, first, store).GetAwaiter().GetResult();

        store.Items[1].Category = "completed"; store.Items[1].Rev++;      // remote: done
        p.Tasks[0].PercentComplete = 100;                                  // local: done
        var items = DevOpsSync.Compare(p, store.Items);
        Assert.Equal(2, items.Count);
        foreach (var i in items) { i.Receive = i.CanReceive; i.Send = i.CanSend && !i.CanReceive; }
        var res = DevOpsSync.ApplyAsync(p, items, store.Items, store).GetAwaiter().GetResult();
        Assert.Equal(100, p.Tasks[1].PercentComplete);
        Assert.Single(store.Updated);
        Assert.Empty(DevOpsSync.Compare(p, store.Items.Select(r => { if (r.Id == store.Items[0].Id) r.Category = "completed"; return r; }).ToList()));
    }

    [Fact]
    public void UntickedItemsAreLeftAlone()
    {
        var p = Plan();
        var store = new FakeStore();
        var items = DevOpsSync.Compare(p, store.Items);   // nothing ticked: Send is false
        DevOpsSync.ApplyAsync(p, items, store.Items, store).GetAwaiter().GetResult();
        Assert.Empty(store.Created);
        Assert.All(p.Tasks, t => Assert.Null(t.DevOpsId));
    }

    [Fact]
    public void DocumentationAndLinkSurviveSaveAndLoad()
    {
        var p = SampleProject.Create("Doc", new DateTime(2026, 1, 5));
        p.Adrs.Add(new Adr { Id = 9, Title = "Use PostgreSQL", Decision = "yes", Status = AdrStatus.Accepted });
        p.Runbooks.Add(new Runbook { Id = 1, Title = "Restart", Steps = ["stop", "start"] });
        p.Specs.Add(new Specification { Id = 1, Title = "Spec", Requirements = { new SpecRequirement { Id = 1, Text = "r" } } });
        p.DevOps = new DevOpsLink { Organization = "https://dev.azure.com/x", Project = "P", SyncDates = true, ProtectedToken = SecretBox.Protect("secret-pat-123") };
        p.Tasks[0].DevOpsId = 55; p.Tasks[0].DevOpsBase = new DevOpsSnapshot { Rev = 3, Title = "a" };
        var q = ProjectFile.FromJson(ProjectFile.ToJson(p));
        Assert.Contains(q.Adrs, a => a.Title == "Use PostgreSQL" && a.Status == AdrStatus.Accepted);
        Assert.Equal(["stop", "start"], q.Runbooks.Single(r => r.Title == "Restart").Steps);
        Assert.Single(q.Specs.Single(s => s.Title == "Spec").Requirements);
        Assert.True(q.DevOps!.SyncDates);
        Assert.Equal("secret-pat-123", SecretBox.Unprotect(q.DevOps.ProtectedToken));
        Assert.DoesNotContain("secret-pat-123", q.DevOps.ProtectedToken);
        Assert.Equal(55, q.Tasks[0].DevOpsId); Assert.Equal(3, q.Tasks[0].DevOpsBase!.Rev);
        Assert.DoesNotContain("secret-pat-123", ProjectFile.ToJson(p));
    }
}

public class DevOpsImportTests
{
    private static Stilo.Office.DevOps.Sync.RemoteItem R(int id, string type, string title, int? parent = null, string? who = null, string cat = "proposed") =>
        new() { Id = id, Type = type, Title = title, ParentId = parent, AssignedToName = who, Category = cat, State = cat, EstimateHours = 16 };

    [Fact]
    public void ImportPutsTheChosenItemsUnderASummaryAndAddsTheTeamPeople()
    {
        var p = new ProjectPlan { Start = new DateTime(2026, 3, 2) };
        var sel = new Stilo.Office.DevOps.Sync.ImportSelection
        {
            ProjectName = "Portal",
            Items = { R(1, "Feature", "F"), R(2, "Task", "T1", 1, "Ann"), R(3, "Task", "T2", 1, "Bob", "completed") },
            People = { new Stilo.Office.DevOps.Sync.TeamMember("Carl", "carl@x.it") },
        };
        Assert.Equal(3, Stilo.Office.DevOps.Sync.DevOpsImport.Apply(p, sel));
        Assert.Equal("Portal", p.Tasks[0].Name); Assert.True(p.Tasks[0].IsSummary);
        Assert.Equal([1, 2, 3, 3], p.Tasks.Select(t => t.OutlineLevel).ToArray());
        Assert.Contains(p.Resources, r => r.Name == "Carl" && r.Email == "carl@x.it");
        Assert.Contains(p.Resources, r => r.Name == "Ann");
        Assert.Equal(0, Stilo.Office.DevOps.Sync.DevOpsImport.Apply(p, sel));   // already in the plan: nothing doubled
        Assert.Equal(4, p.Tasks.Count);
    }
}

public class ConnectionStoreTests
{
    private static string Temp() => Path.Combine(Path.GetTempPath(), "stilo-conn-" + Guid.NewGuid().ToString("N") + ".enc");

    [Fact]
    public void WholeFileIsEncryptedAndComesBack()
    {
        var path = Temp();
        try
        {
            var s = new ConnectionStore(path);
            s.Save(new SavedConnection { Name = "Acme DevOps", Url = "https://dev.azure.com/acme", Token = "SECRET-TOKEN-123", Extra = { ["project"] = "Portal" } });
            var raw = File.ReadAllText(path);
            Assert.DoesNotContain("Acme", raw); Assert.DoesNotContain("acme", raw); Assert.DoesNotContain("SECRET", raw); Assert.DoesNotContain("Portal", raw);
            var again = new ConnectionStore(path);
            var c = Assert.Single(again.All);
            Assert.Equal("SECRET-TOKEN-123", c.Token); Assert.Equal("Portal", c.Extra["project"]); Assert.False(again.Unreadable);
            Assert.True(again.Remove(c.Id)); Assert.Empty(new ConnectionStore(path).All);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ADamagedFileIsNotOverwritten()
    {
        var path = Temp();
        try
        {
            File.WriteAllText(path, "dpapi:AAAA-not-valid");
            var s = new ConnectionStore(path);
            Assert.True(s.Unreadable);
            Assert.Throws<InvalidOperationException>(() => s.Save(new SavedConnection { Name = "x" }));
            Assert.Equal("dpapi:AAAA-not-valid", File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }
}
