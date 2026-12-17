using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Documentazione del progetto: decisioni di architettura (ADR), specifiche con requisiti tracciabili e runbook operativi.</summary>
public sealed class DocsView : UserControl
{
    private readonly ProjectPlan _plan;
    private readonly StackPanel _host = new() { Spacing = 8, Margin = new Thickness(22, 8, 22, 28) };

    public event Action? Changed;
    public event Action<string>? Notice;

    public DocsView(ProjectPlan plan)
    {
        _plan = plan;
        Content = new ScrollViewer { Content = _host, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Reload();
    }

    private static string T(string k) => Loc.T("prj." + k);
    private string Who(int? id) => _plan.Resources.FirstOrDefault(r => r.Id == id)?.Name ?? "–";
    private void Update() { Reload(); Changed?.Invoke(); }

    private List<(string, object?)> People() => new List<(string, object?)> { (Loc.T("prj.role.none"), null) }.Concat(_plan.Resources.Select(r => (r.Name, (object?)r.Id))).ToList();
    private static List<(string, object?)> Enum2<TEnum>(string prefix) where TEnum : struct, Enum => Enum.GetValues<TEnum>().Select(v => (Loc.T(prefix + v.ToString().ToLowerInvariant()), (object?)v)).ToList();

    private static Control Badge(string text, string color) => new Border
    {
        Background = PUi.Br(color, 0.14), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = text, Foreground = PUi.Br(color), FontSize = 11.5, FontWeight = FontWeight.SemiBold },
    };

    private static string AdrColor(AdrStatus s) => s switch { AdrStatus.Accepted => "#2F7D3E", AdrStatus.Proposed => "#1F6FD6", AdrStatus.Rejected => "#C0392B", AdrStatus.Deprecated => "#B45309", _ => "#64748B" };
    private static string SpecColor(SpecStatus s) => s switch { SpecStatus.Approved or SpecStatus.Implemented => "#2F7D3E", SpecStatus.InReview => "#D9822B", SpecStatus.Obsolete => "#64748B", _ => "#1F6FD6" };
    private static string SevColor(RunbookSeverity s) => s switch { RunbookSeverity.Critical => "#C0392B", RunbookSeverity.High => "#D9822B", RunbookSeverity.Medium => "#1F6FD6", _ => "#64748B" };

    public void Reload()
    {
        _host.Children.Clear();

        // ── ADR ──
        const string AW = "0.9*,2.6*,1.1*,1*,1.2*,420";
        _host.Children.Add(PTable.Section("prj.docs.adrs", "prj.docs.addAdr", AddAdr, ExportAll, "prj.docs.exportAll"));
        _host.Children.Add(new TextBlock { Text = Loc.T("prj.docs.adrHelp"), FontSize = 12, Foreground = PUi.Muted, TextWrapping = TextWrapping.Wrap });
        _host.Children.Add(PTable.Row(AW, true, ["ID", Loc.T("prj.x.title"), Loc.T("prj.x.status"), Loc.T("prj.x.date"), Loc.T("prj.docs.deciders")], null));
        foreach (var a in _plan.Adrs.OrderByDescending(a => a.Id))
            _host.Children.Add(PTable.Row(AW, false, [a.Code, a.Title, Badge(Loc.T("prj.adr." + a.Status.ToString().ToLowerInvariant()), AdrColor(a.Status)), PUi.Date(a.Date), Who(a.OwnerId), ""],
                PTable.Actions(("prj.att.button", () => AttachFiles(a.Code + " " + a.Title, a.Attachments), false), ("prj.docs.md", () => SaveMd(a.Code + "-" + Slug(a.Title), DocsExport.AdrMarkdown(_plan, a, T)), false), ("prj.edit.short", () => EditAdr(a), false), ("prj.delete", () => { _plan.Adrs.Remove(a); foreach (var o in _plan.Adrs.Where(o => o.SupersededBy == a.Id)) o.SupersededBy = null; Update(); }, true))));
        if (_plan.Adrs.Count == 0) _host.Children.Add(PTable.Empty("prj.docs.noAdrs"));

        // ── specifiche ──
        const string SW = "0.9*,2*,0.8*,1.1*,1.2*,1.1*,560";
        _host.Children.Add(new Border { Height = 14 });
        _host.Children.Add(PTable.Section("prj.docs.specs", "prj.docs.addSpec", AddSpec));
        _host.Children.Add(PTable.Row(SW, true, ["ID", Loc.T("prj.x.title"), Loc.T("prj.docs.version"), Loc.T("prj.x.status"), Loc.T("prj.x.owner"), Loc.T("prj.docs.requirementsCol")], null));
        foreach (var s in _plan.Specs.OrderBy(s => s.Id))
        {
            var prog = s.Requirements.Count == 0 ? "–" : $"{s.DoneCount}/{s.Requirements.Count}";
            _host.Children.Add(PTable.Row(SW, false, [s.Code, s.Title, s.Version, Badge(Loc.T("prj.spec." + s.Status.ToString().ToLowerInvariant()), SpecColor(s.Status)), Who(s.OwnerId), prog, ""],
                PTable.Actions(("prj.docs.requirements", () => OpenRequirements(s), false), ("prj.att.button", () => AttachFiles(s.Code + " " + s.Title, s.Attachments), false), ("prj.docs.md", () => SaveMd(s.Code + "-" + Slug(s.Title), DocsExport.SpecMarkdown(_plan, s, T)), false), ("prj.edit.short", () => EditSpec(s), false), ("prj.delete", () => { _plan.Specs.Remove(s); Update(); }, true))));
        }
        if (_plan.Specs.Count == 0) _host.Children.Add(PTable.Empty("prj.docs.noSpecs"));

        // ── runbook ──
        const string RW = "0.9*,1.8*,1.1*,1*,1.2*,1.2*,560";
        _host.Children.Add(new Border { Height = 14 });
        _host.Children.Add(PTable.Section("prj.docs.runbooks", "prj.docs.addRunbook", AddRunbook));
        _host.Children.Add(PTable.Row(RW, true, ["ID", Loc.T("prj.x.title"), Loc.T("prj.x.service"), Loc.T("prj.x.severity"), Loc.T("prj.x.owner"), Loc.T("prj.docs.review")], null));
        foreach (var r in _plan.Runbooks.OrderBy(r => r.Id))
        {
            var due = r.NextReview;
            var stale = due is { } d && d.Date < _plan.Today;
            var review = new TextBlock { Text = r.LastReviewed == null ? Loc.T("prj.docs.neverReviewed") : Loc.T("prj.docs.nextReview", PUi.Date(due!.Value)), FontSize = 12.5, Foreground = stale || r.LastReviewed == null ? PUi.Crit : PUi.Muted, VerticalAlignment = VerticalAlignment.Center };
            _host.Children.Add(PTable.Row(RW, false, [r.Code, r.Title, r.Service ?? "–", Badge(Loc.T("prj.rb." + r.Severity.ToString().ToLowerInvariant()), SevColor(r.Severity)), Who(r.OwnerId), review, ""],
                PTable.Actions(("prj.att.button", () => AttachFiles(r.Code + " " + r.Title, r.Attachments), false), ("prj.docs.reviewed", () => { r.LastReviewed = _plan.Today; Update(); }, false), ("prj.docs.md", () => SaveMd(r.Code + "-" + Slug(r.Title), DocsExport.RunbookMarkdown(_plan, r, T)), false), ("prj.edit.short", () => EditRunbook(r), false), ("prj.delete", () => { _plan.Runbooks.Remove(r); Update(); }, true))));
        }
        if (_plan.Runbooks.Count == 0) _host.Children.Add(PTable.Empty("prj.docs.noRunbooks"));
    }

    private async void AttachFiles(string title, List<Attachment> list)
    {
        var w = new AttachmentsWindow(title, list);
        w.Changed += () => Changed?.Invoke();
        await PTable.Show(this, w);
        Reload();
    }

    private static string Slug(string s) => new string(s.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');

    private async void SaveMd(string name, string text)
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
        {
            SuggestedFileName = name + ".md", DefaultExtension = "md",
            FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType("Markdown") { Patterns = ["*.md"] }],
        });
        if (file == null) return;
        try
        {
            await using var s = await file.OpenWriteAsync();
            s.SetLength(0);
            await s.WriteAsync(new System.Text.UTF8Encoding(false).GetBytes(text));
            Notice?.Invoke(Loc.T("prj.export.done", file.Name));
        }
        catch (Exception ex) { Notice?.Invoke(Loc.T("prj.export.err", ex.Message)); }
    }

    private void ExportAll() => SaveMd(Slug(_plan.Name) + "-docs", DocsExport.AllMarkdown(_plan, T));

    // ── ADR ──
    private IEnumerable<Field> AdrFields(Adr a) =>
    [
        new() { Label = "prj.x.title", Kind = FieldKind.Text, Required = true, Get = () => a.Title, Set = v => a.Title = (string)v! },
        new() { Label = "prj.x.status", Kind = FieldKind.Combo, Options = Enum2<AdrStatus>("prj.adr."), Get = () => a.Status, Set = v => a.Status = (AdrStatus)v! },
        new() { Label = "prj.x.date", Kind = FieldKind.Date, Get = () => a.Date, Set = v => a.Date = (DateTime)v! },
        new() { Label = "prj.docs.deciders", Kind = FieldKind.Combo, Options = People(), Get = () => a.OwnerId, Set = v => a.OwnerId = (int?)v },
        new() { Label = "prj.docs.supersededBy", Kind = FieldKind.Combo, Options = new List<(string, object?)> { (Loc.T("prj.role.none"), null) }.Concat(_plan.Adrs.Where(o => o.Id != a.Id).Select(o => (o.Code + " – " + o.Title, (object?)o.Id))).ToList(), Get = () => a.SupersededBy, Set = v => a.SupersededBy = (int?)v },
        new() { Label = "prj.md.context", Kind = FieldKind.Multiline, Height = 80, Get = () => a.Context, Set = v => a.Context = Txt(v) },
        new() { Label = "prj.md.decision", Kind = FieldKind.Multiline, Height = 80, Get = () => a.Decision, Set = v => a.Decision = Txt(v) },
        new() { Label = "prj.md.consequences", Kind = FieldKind.Multiline, Height = 80, Get = () => a.Consequences, Set = v => a.Consequences = Txt(v) },
        new() { Label = "prj.md.alternatives", Kind = FieldKind.Multiline, Height = 70, Get = () => a.Alternatives, Set = v => a.Alternatives = Txt(v) },
    ];
    private static string? Txt(object? v) => string.IsNullOrWhiteSpace((string?)v) ? null : (string)v!;

    private async void AddAdr()
    {
        var a = new Adr { Id = ProjectPlan.NextId(_plan.Adrs.Select(x => x.Id)), Date = _plan.Today };
        if (await PTable.Show(this, new FieldsWindow("prj.docs.adrTitle", AdrFields(a)))) { _plan.Adrs.Add(a); Update(); }
    }
    private async void EditAdr(Adr a) { if (await PTable.Show(this, new FieldsWindow("prj.docs.adrTitle", AdrFields(a)))) Update(); }

    // ── specifiche ──
    private IEnumerable<Field> SpecFields(Specification s) =>
    [
        new() { Label = "prj.x.title", Kind = FieldKind.Text, Required = true, Get = () => s.Title, Set = v => s.Title = (string)v! },
        new() { Label = "prj.docs.version", Kind = FieldKind.Text, Get = () => s.Version, Set = v => s.Version = string.IsNullOrWhiteSpace((string?)v) ? "1.0" : (string)v! },
        new() { Label = "prj.x.status", Kind = FieldKind.Combo, Options = Enum2<SpecStatus>("prj.spec."), Get = () => s.Status, Set = v => s.Status = (SpecStatus)v! },
        new() { Label = "prj.x.owner", Kind = FieldKind.Combo, Options = People(), Get = () => s.OwnerId, Set = v => s.OwnerId = (int?)v },
        new() { Label = "prj.md.goal", Kind = FieldKind.Multiline, Height = 70, Get = () => s.Goal, Set = v => s.Goal = Txt(v) },
        new() { Label = "prj.md.scope", Kind = FieldKind.Multiline, Height = 70, Get = () => s.Scope, Set = v => s.Scope = Txt(v) },
        new() { Label = "prj.md.notes", Kind = FieldKind.Multiline, Height = 60, Get = () => s.Notes, Set = v => s.Notes = Txt(v) },
    ];

    private async void AddSpec()
    {
        var s = new Specification { Id = ProjectPlan.NextId(_plan.Specs.Select(x => x.Id)) };
        if (await PTable.Show(this, new FieldsWindow("prj.docs.specTitle", SpecFields(s)))) { _plan.Specs.Add(s); Update(); }
    }
    private async void EditSpec(Specification s) { if (await PTable.Show(this, new FieldsWindow("prj.docs.specTitle", SpecFields(s)))) Update(); }

    private async void OpenRequirements(Specification s)
    {
        var w = new RequirementsWindow(_plan, s);
        w.Changed += () => Changed?.Invoke();
        await PTable.Show(this, w);
        Update();
    }

    // ── runbook ──
    private IEnumerable<Field> RunbookFields(Runbook r) =>
    [
        new() { Label = "prj.x.title", Kind = FieldKind.Text, Required = true, Get = () => r.Title, Set = v => r.Title = (string)v! },
        new() { Label = "prj.x.service", Kind = FieldKind.Text, Get = () => r.Service, Set = v => r.Service = Txt(v) },
        new() { Label = "prj.x.severity", Kind = FieldKind.Combo, Options = Enum2<RunbookSeverity>("prj.rb."), Get = () => r.Severity, Set = v => r.Severity = (RunbookSeverity)v! },
        new() { Label = "prj.x.owner", Kind = FieldKind.Combo, Options = People(), Get = () => r.OwnerId, Set = v => r.OwnerId = (int?)v },
        new() { Label = "prj.md.trigger", Kind = FieldKind.Multiline, Height = 60, Get = () => r.Trigger, Set = v => r.Trigger = Txt(v) },
        new() { Label = "prj.docs.stepsField", Kind = FieldKind.Multiline, Height = 130, Get = () => string.Join("\n", r.Steps), Set = v => r.Steps = ((string)v!).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList() },
        new() { Label = "prj.md.rollback", Kind = FieldKind.Multiline, Height = 60, Get = () => r.Rollback, Set = v => r.Rollback = Txt(v) },
        new() { Label = "prj.md.contacts", Kind = FieldKind.Multiline, Height = 60, Get = () => r.Contacts, Set = v => r.Contacts = Txt(v) },
        new() { Label = "prj.docs.reviewEvery", Kind = FieldKind.Number, Max = 3650, Get = () => (double)r.ReviewEveryDays, Set = v => r.ReviewEveryDays = Math.Max(1, (int)(double)v!) },
    ];

    private async void AddRunbook()
    {
        var r = new Runbook { Id = ProjectPlan.NextId(_plan.Runbooks.Select(x => x.Id)), LastReviewed = _plan.Today };
        if (await PTable.Show(this, new FieldsWindow("prj.docs.runbookTitle", RunbookFields(r)))) { _plan.Runbooks.Add(r); Update(); }
    }
    private async void EditRunbook(Runbook r) { if (await PTable.Show(this, new FieldsWindow("prj.docs.runbookTitle", RunbookFields(r)))) Update(); }
}

/// <summary>I requisiti di una specifica: priorità (MoSCoW), criteri di accettazione e attività che li realizza.</summary>
internal sealed class RequirementsWindow : Window
{
    private const string W = "0.5*,3*,0.9*,2*,1.5*,0.6*,230";
    private readonly ProjectPlan _plan;
    private readonly Specification _spec;
    private readonly StackPanel _list = new() { Spacing = 0 };
    public event Action? Changed;

    public RequirementsWindow(ProjectPlan plan, Specification spec)
    {
        _plan = plan; _spec = spec;
        Title = spec.Code + " – " + spec.Title;
        Width = 1100; Height = 620; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = PUi.Bg;
        var close = new Button { Content = Loc.T("prj.docs.close"), Padding = new Thickness(16, 6), HorizontalAlignment = HorizontalAlignment.Right };
        close.Click += (_, _) => Close(true);
        var root = new DockPanel { Margin = new Thickness(20) };
        DockPanel.SetDock(close, Dock.Bottom); root.Children.Add(close);
        var head = PTable.Section("prj.docs.requirements", "prj.docs.addRequirement", Add);
        DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);
        root.Children.Add(new ScrollViewer { Content = _list, Margin = new Thickness(0, 6) });
        Content = root;
        Reload();
    }

    private void Reload()
    {
        _list.Children.Clear();
        _list.Children.Add(PTable.Row(W, true, ["ID", Loc.T("prj.docs.requirement"), Loc.T("prj.docs.priority"), Loc.T("prj.docs.acceptance"), Loc.T("prj.docs.implementedBy"), Loc.T("prj.docs.done")], null));
        foreach (var r in _spec.Requirements)
        {
            var done = new CheckBox { IsChecked = r.Done, VerticalAlignment = VerticalAlignment.Center };
            done.IsCheckedChanged += (_, _) => { r.Done = done.IsChecked == true; Changed?.Invoke(); };
            var task = _plan.Tasks.FirstOrDefault(t => t.Id == r.TaskId)?.Name ?? "–";
            _list.Children.Add(PTable.Row(W, false, ["R" + r.Id, r.Text, Loc.T("prj.prio." + r.Priority.ToString().ToLowerInvariant()), r.Acceptance ?? "", task, done, ""],
                PTable.Actions(("prj.edit.short", () => Edit(r), false), ("prj.delete", () => { _spec.Requirements.Remove(r); Reload(); Changed?.Invoke(); }, true))));
        }
        if (_spec.Requirements.Count == 0) _list.Children.Add(PTable.Empty("prj.docs.noRequirements"));
    }

    private IEnumerable<Field> Fields(SpecRequirement r) =>
    [
        new() { Label = "prj.docs.requirement", Kind = FieldKind.Multiline, Required = true, Height = 70, Get = () => r.Text, Set = v => r.Text = (string)v! },
        new() { Label = "prj.docs.priority", Kind = FieldKind.Combo, Options = Enum.GetValues<Priority>().Select(p => (Loc.T("prj.prio." + p.ToString().ToLowerInvariant()), (object?)p)).ToList(), Get = () => r.Priority, Set = v => r.Priority = (Priority)v! },
        new() { Label = "prj.docs.acceptance", Kind = FieldKind.Multiline, Height = 70, Get = () => r.Acceptance, Set = v => r.Acceptance = string.IsNullOrWhiteSpace((string?)v) ? null : (string)v! },
        new() { Label = "prj.docs.implementedBy", Kind = FieldKind.Combo, Options = new List<(string, object?)> { (Loc.T("prj.role.none"), null) }.Concat(_plan.Tasks.Where(t => !t.IsSummary).Select(t => (t.Wbs + "  " + t.Name, (object?)t.Id))).ToList(), Get = () => r.TaskId, Set = v => r.TaskId = (int?)v },
        new() { Label = "prj.docs.done", Kind = FieldKind.Check, Get = () => r.Done, Set = v => r.Done = (bool)v! },
    ];

    private async void Add()
    {
        var r = new SpecRequirement { Id = _spec.NextRequirementId() };
        if (await PTable.Show(this, new FieldsWindow("prj.docs.requirement", Fields(r)))) { _spec.Requirements.Add(r); Reload(); Changed?.Invoke(); }
    }

    private async void Edit(SpecRequirement r) { if (await PTable.Show(this, new FieldsWindow("prj.docs.requirement", Fields(r)))) { Reload(); Changed?.Invoke(); } }
}
