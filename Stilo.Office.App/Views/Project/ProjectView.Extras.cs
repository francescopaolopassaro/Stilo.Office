using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;
using SavedView = Stilo.Office.Project.SavedView;

namespace Stilo.Office.App.Views.Project;

/// <summary>Viste salvate e filtri, linee di base multiple, rapporti, sottoprogetti e campi personalizzati.</summary>
public sealed partial class ProjectView
{
    private readonly ProjectViewFilter _filter = new();
    private ComboBox _views = null!;
    private TextBox _search = null!;

    /// <summary>Vista attiva: tutto quello che non rientra non compare in griglia, Gantt e rete.</summary>
    internal sealed class ProjectViewFilter { public SavedView Def = new(); }

    private List<ProjectTask> Filtered(IEnumerable<ProjectTask> tasks) => _filter.Def.Apply(_plan, tasks);

    private void AddFilterTools(Panel tools)
    {
        _search = new TextBox { Watermark = Loc.T("prj.view.search"), Width = 170, Height = 28, MinHeight = 28, Padding = new Thickness(8, 3) };
        _search.TextChanged += (_, _) => { _filter.Def.Text = _search.Text; Refresh(); };
        tools.Children.Add(_search);

        _views = new ComboBox { Width = 170, Height = 28, MinHeight = 28, Padding = new Thickness(8, 2) };
        _views.SelectionChanged += (_, _) =>
        {
            if (_views.SelectedItem is ComboBoxItem { Tag: SavedView v }) { CopyView(v, _filter.Def); _search.Text = v.Text; }
            else if (_views.SelectedIndex == 0) { CopyView(new SavedView(), _filter.Def); _search.Text = ""; }
            Refresh();
        };
        tools.Children.Add(_views);
        ReloadViews();

        var more = new Button { Content = Loc.T("prj.view.filters") + " ▾", Padding = new Thickness(10, 4), Background = PUi.HeaderBg, BorderBrush = PUi.Line };
        var fly = new MenuFlyout();
        MenuItem Check(string key, Func<bool> get, Action<bool> set)
        {
            var mi = new MenuItem { Header = Loc.T(key), Icon = new CheckBox { IsChecked = get(), IsHitTestVisible = false } };
            mi.Click += (_, _) => { set(!get()); ((CheckBox)mi.Icon!).IsChecked = get(); Refresh(); };
            return mi;
        }
        fly.Items.Add(Check("prj.view.onlyCritical", () => _filter.Def.OnlyCritical, v => _filter.Def.OnlyCritical = v));
        fly.Items.Add(Check("prj.view.onlyLate", () => _filter.Def.OnlyLate, v => _filter.Def.OnlyLate = v));
        fly.Items.Add(Check("prj.view.hideDone", () => _filter.Def.HideCompleted, v => _filter.Def.HideCompleted = v));
        var who = new MenuItem { Header = Loc.T("prj.view.person") };
        void Person(string text, int? id) { var mi = new MenuItem { Header = text }; mi.Click += (_, _) => { _filter.Def.ResourceId = id; Refresh(); }; who.Items.Add(mi); }
        Person(Loc.T("prj.view.anyone"), null);
        foreach (var r in _plan.Resources) Person(r.Name, r.Id);
        fly.Items.Add(who);
        fly.Items.Add(new Separator());
        var save = new MenuItem { Header = Loc.T("prj.view.save") }; save.Click += (_, _) => SaveView();
        var del = new MenuItem { Header = Loc.T("prj.view.delete") }; del.Click += (_, _) => DeleteView();
        var fields = new MenuItem { Header = Loc.T("prj.view.customFields") }; fields.Click += (_, _) => ManageFields();
        fly.Items.Add(save); fly.Items.Add(del); fly.Items.Add(new Separator()); fly.Items.Add(fields);
        more.Flyout = fly;
        tools.Children.Add(more);
    }

    private static void CopyView(SavedView from, SavedView to)
    {
        to.Name = from.Name; to.Text = from.Text; to.OnlyCritical = from.OnlyCritical; to.OnlyLate = from.OnlyLate; to.HideCompleted = from.HideCompleted;
        to.ResourceId = from.ResourceId; to.CustomFieldId = from.CustomFieldId; to.CustomValue = from.CustomValue;
    }

    private void ReloadViews()
    {
        _views.Items.Clear();
        _views.Items.Add(new ComboBoxItem { Content = Loc.T("prj.view.all") });
        foreach (var v in _plan.Views) _views.Items.Add(new ComboBoxItem { Content = v.Name, Tag = v });
        _views.SelectedIndex = 0;
    }

    private async void SaveView()
    {
        var name = string.IsNullOrWhiteSpace(_filter.Def.Name) ? "" : _filter.Def.Name;
        var f = new FieldsWindow("prj.view.save", [new Field { Label = "prj.x.name", Kind = FieldKind.Text, Required = true, Get = () => name, Set = v => name = ((string?)v ?? "").Trim() }]);
        if (!await PTable.Show(this, f) || name.Length == 0) return;
        var v = new SavedView(); CopyView(_filter.Def, v); v.Name = name;
        _plan.Views.RemoveAll(x => x.Name == name); _plan.Views.Add(v);
        Changed(false); ReloadViews();
        _views.SelectedIndex = _plan.Views.FindIndex(x => x.Name == name) + 1;
    }

    private void DeleteView()
    {
        if (_views.SelectedItem is ComboBoxItem { Tag: SavedView v }) { _plan.Views.Remove(v); Changed(false); ReloadViews(); }
    }

    private async void ManageFields()
    {
        var w = new CustomFieldsWindow(_plan);
        await PTable.Show(this, w);
        Changed(false);
    }

    // ── linee di base ──
    internal int ShowBaseline = -1;

    private Button BaselineButton()
    {
        var b = new Button { Content = Loc.T("prj.base.button"), Foreground = Brushes.White, Background = Brushes.Transparent, BorderBrush = PUi.Br("#FFFFFF", 0.6), Padding = new Thickness(10, 3) };
        var fly = new MenuFlyout();
        var set = new MenuItem { Header = Loc.T("prj.base.set") };
        var show = new MenuItem { Header = Loc.T("prj.base.show") };
        var clear = new MenuItem { Header = Loc.T("prj.base.clear") };
        var none = new MenuItem { Header = Loc.T("prj.base.none") }; none.Click += (_, _) => { ShowBaseline = -1; _timeline.ShowBaseline = -1; _timeline.InvalidateVisual(); };
        show.Items.Add(none);
        for (var n = 0; n <= Baselines.Max; n++)
        {
            var k = n; var label = Loc.T("prj.base.n", n);
            var s = new MenuItem { Header = label }; s.Click += (_, _) => { Baselines.Set(_plan, k); Changed(false); SetStatus(Loc.T("prj.base.saved", k), error: false); };
            set.Items.Add(s);
            var sh = new MenuItem { Header = label }; sh.Click += (_, _) =>
            {
                if (!Baselines.IsSet(_plan, k)) { SetStatus(Loc.T("prj.base.empty", k), error: true); return; }
                ShowBaseline = k; _timeline.ShowBaseline = k; SetMode(Mode.Gantt); _timeline.InvalidateVisual();
            };
            show.Items.Add(sh);
            var c = new MenuItem { Header = label }; c.Click += (_, _) => { Baselines.Clear(_plan, k); if (ShowBaseline == k) { ShowBaseline = -1; _timeline.ShowBaseline = -1; } Changed(false); };
            clear.Items.Add(c);
        }
        fly.Items.Add(set); fly.Items.Add(show); fly.Items.Add(clear);
        b.Flyout = fly;
        return b;
    }

    // ── rapporti, sottoprogetti ──
    private void ExtendExchangeMenu(MenuFlyout menu)
    {
        menu.Items.Add(new Separator());
        var rep = new MenuItem { Header = Loc.T("prj.rep.menu") };
        foreach (var k in Enum.GetValues<Stilo.Office.Project.ReportKind>())
        {
            var kind = k; var mi = new MenuItem { Header = Loc.T("prj.rep." + k.ToString().ToLowerInvariant()) };
            mi.Click += (_, _) => SaveReport(kind);
            rep.Items.Add(mi);
        }
        menu.Items.Add(rep);
        var ins = new MenuItem { Header = Loc.T("prj.sub.insert") }; ins.Click += (_, _) => InsertSubproject();
        var refresh = new MenuItem { Header = Loc.T("prj.sub.refresh") }; refresh.Click += (_, _) =>
        {
            if (Selected is { SubprojectPath: not null } t && Subprojects.Refresh(_plan, t)) { Changed(); SetStatus(Loc.T("prj.sub.refreshed"), error: false); }
            else SetStatus(Loc.T("prj.sub.pick"), error: true);
        };
        menu.Items.Add(ins); menu.Items.Add(refresh);
        var dimp = new MenuItem { Header = Loc.T("prj.dimp.menu") };
        dimp.Click += async (_, _) =>
        {
            var w = new DevOpsImportWindow(_plan);
            w.Imported += () => Changed();
            await PTable.Show(this, w);
            ReloadPanels();
        };
        menu.Items.Insert(menu.Items.Count - 3, dimp);
    }

    private async void SaveReport(Stilo.Office.Project.ReportKind kind)
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
        {
            SuggestedFileName = _plan.Name + " - " + Loc.T("prj.rep." + kind.ToString().ToLowerInvariant()) + ".html", DefaultExtension = "html",
            FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType("HTML") { Patterns = ["*.html"] }],
        });
        if (file == null) return;
        try
        {
            using var veil = StiloBusy.Show(this, Loc.T("prj.busy.report"));
            var html = await Task.Run(() => Stilo.Office.Project.Reports.Html(_plan, kind, k => Loc.T("prj." + k)));
            await using var s = await file.OpenWriteAsync();
            s.SetLength(0);
            await s.WriteAsync(new System.Text.UTF8Encoding(false).GetBytes(html));
            SetStatus(Loc.T("prj.export.done", file.Name), error: false);
        }
        catch (Exception ex) { SetStatus(Loc.T("prj.export.err", ex.Message), error: true); }
    }

    private async void InsertSubproject()
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            AllowMultiple = false, FileTypeFilter = [new Avalonia.Platform.Storage.FilePickerFileType("Stilo Project") { Patterns = ["*.sprj"] }],
        });
        if (files.Count == 0 || Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(files[0]) is not { } path) return;
        try
        {
            using var veil = StiloBusy.Show(this, Loc.T("prj.busy.import"));
            var sub = await Task.Run(() => ProjectFile.Load(path));
            Subprojects.Insert(_plan, sub, path);
            Changed();
            SetStatus(Loc.T("prj.sub.inserted", Path.GetFileNameWithoutExtension(path)), error: false);
        }
        catch (Exception ex) { SetStatus(Loc.T("prj.exchange.err", ex.Message), error: true); }
    }
}

/// <summary>Elenco dei campi personalizzati del progetto: nome e tipo; i valori si scrivono nell'editor dell'attività.</summary>
internal sealed class CustomFieldsWindow : Window
{
    private readonly ProjectPlan _plan;
    private readonly StackPanel _rows = new() { Spacing = 6 };

    public CustomFieldsWindow(ProjectPlan plan)
    {
        _plan = plan;
        Title = Loc.T("prj.view.customFields"); Width = 520; Height = 420; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = PUi.Bg;
        var add = new Button { Content = Loc.T("prj.fields.add"), Background = PUi.Accent, Foreground = Brushes.White, Padding = new Thickness(14, 6) };
        add.Click += async (_, _) =>
        {
            var name = ""; var kind = CustomFieldKind.Text;
            var f = new FieldsWindow("prj.fields.add", [
                new Field { Label = "prj.x.name", Kind = FieldKind.Text, Required = true, Get = () => name, Set = v => name = ((string?)v ?? "").Trim() },
                new Field { Label = "prj.x.kind", Kind = FieldKind.Combo, Options = Enum.GetValues<CustomFieldKind>().Select(k => (Loc.T("prj.fields.kind." + k.ToString().ToLowerInvariant()), (object?)k)).ToList(), Get = () => kind, Set = v => kind = (CustomFieldKind)v! },
            ]);
            if (!await PTable.Show(this, f) || name.Length == 0) return;
            _plan.CustomFields.Add(new CustomField { Id = ProjectPlan.NextId(_plan.CustomFields.Select(x => x.Id)), Name = name, Kind = kind });
            Reload();
        };
        var close = new Button { Content = Loc.T("prj.docs.close"), Padding = new Thickness(14, 6), HorizontalAlignment = HorizontalAlignment.Right };
        close.Click += (_, _) => Close(true);
        var root = new DockPanel { Margin = new Thickness(20) };
        DockPanel.SetDock(close, Dock.Bottom); root.Children.Add(close);
        DockPanel.SetDock(add, Dock.Top); add.Margin = new Thickness(0, 0, 0, 10); root.Children.Add(add);
        root.Children.Add(new ScrollViewer { Content = _rows });
        Content = root;
        Reload();
    }

    private void Reload()
    {
        _rows.Children.Clear();
        foreach (var f in _plan.CustomFields.ToList())
        {
            var del = new Button { Content = Loc.T("prj.delete"), Foreground = PUi.Crit, Padding = new Thickness(10, 3) };
            del.Click += (_, _) => { _plan.CustomFields.Remove(f); foreach (var t in _plan.Tasks) t.Custom.Remove(f.Id); Reload(); };
            var row = new DockPanel();
            DockPanel.SetDock(del, Dock.Right); row.Children.Add(del);
            row.Children.Add(new TextBlock { Text = f.Name + "  ·  " + Loc.T("prj.fields.kind." + f.Kind.ToString().ToLowerInvariant()), VerticalAlignment = VerticalAlignment.Center });
            _rows.Children.Add(row);
        }
        if (_plan.CustomFields.Count == 0) _rows.Children.Add(new TextBlock { Text = Loc.T("prj.fields.none"), Foreground = PUi.Muted });
    }
}
