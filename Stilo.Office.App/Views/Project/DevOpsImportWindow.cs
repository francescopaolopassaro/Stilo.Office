using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Stilo.Office.Core;
using Stilo.Office.DevOps.Sync;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Import from Azure DevOps with the user choosing: which projects, which teams (their people) and which work items. Read-only on the server.</summary>
internal sealed class DevOpsImportWindow : Window
{
    private sealed class Row : INotifyPropertyChanged
    {
        public RemoteItem R = null!; public int Depth; public List<Row> Children = new();
        private bool _on;
        public bool IsChecked { get => _on; set { if (_on == value) return; _on = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class Section
    {
        public string Name = ""; public List<Row> All = new(); public IReadOnlyList<TeamInfo> Teams = Array.Empty<TeamInfo>();
        public HashSet<string> TeamsOn = new(); public bool HideDone = true;
        public ListBox List = new() { Height = 330 };
        public TextBlock Count = new() { Foreground = PUi.Muted, FontSize = 12.5 };
        public List<Row> Visible = new();
    }

    private readonly ProjectPlan _plan;
    private readonly TextBox _org = new() { Watermark = "https://dev.azure.com/organization" };
    private readonly TextBox _token = new() { PasswordChar = '•' };
    private readonly StackPanel _projects = new() { Spacing = 4 };
    private readonly StackPanel _sections = new() { Spacing = 16 };
    private readonly TextBlock _status = new() { Foreground = PUi.Muted, FontSize = 12.5, TextWrapping = TextWrapping.Wrap };
    private readonly Button _load = new() { IsEnabled = false }, _import = new() { IsEnabled = false };
    private readonly List<(string Name, CheckBox Box)> _projectBoxes = new();
    private readonly List<Section> _loaded = new();
    private string _tokenValue = "";
    private readonly ConnectionPicker _picker = new();
    private bool _busy;

    public event Action? Imported;

    public DevOpsImportWindow(ProjectPlan plan)
    {
        _plan = plan;
        Title = Loc.T("prj.dimp.title"); Width = 940; Height = 760; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = PUi.Bg;
        if (plan.DevOps is { } l && !string.IsNullOrWhiteSpace(l.Organization)) { _org.Text = l.Organization; if (SecretBox.Unprotect(l.ProtectedToken) != null) _token.Text = "••••••••"; }

        var connect = new Button { Content = Loc.T("prj.dimp.connect"), Background = PUi.Accent, Foreground = Brushes.White, Padding = new Thickness(16, 7) };
        connect.Click += async (_, _) => await ConnectAsync();
        _load.Content = Loc.T("prj.dimp.load"); _load.Padding = new Thickness(16, 7);
        _load.Click += async (_, _) => await LoadSelectedAsync();
        _import.Content = Loc.T("prj.dimp.import"); _import.Padding = new Thickness(18, 8); _import.Background = PUi.Accent; _import.Foreground = Brushes.White;
        _import.Click += (_, _) => RunImport();
        var close = new Button { Content = Loc.T("prj.docs.close"), Padding = new Thickness(16, 8) }; close.Click += (_, _) => Close();

        var conn = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,12,*,12,Auto"), VerticalAlignment = VerticalAlignment.Bottom };
        conn.Children.Add(Labelled("prj.dimp.org", _org)); var tk = Labelled("prj.dimp.token", _token); Grid.SetColumn(tk, 2); conn.Children.Add(tk);
        Grid.SetColumn(connect, 4); conn.Children.Add(connect);

        _picker.Picked += c => { _org.Text = c.Url; _token.Text = ConnectionVault.Mask; };
        var top = new StackPanel { Spacing = 10, Margin = new Thickness(20, 18, 20, 8) };
        top.Children.Add(_picker);
        top.Children.Add(conn);
        top.Children.Add(_picker.Remember);
        top.Children.Add(new TextBlock { Text = Loc.T("prj.dimp.projects"), FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        top.Children.Add(new ScrollViewer { MaxHeight = 120, Content = _projects });
        top.Children.Add(_load);
        _load.HorizontalAlignment = HorizontalAlignment.Left;

        var bottom = new DockPanel { Margin = new Thickness(20, 8, 20, 16), LastChildFill = false };
        DockPanel.SetDock(close, Dock.Right); DockPanel.SetDock(_import, Dock.Right); _import.Margin = new Thickness(10, 0, 0, 0);
        bottom.Children.Add(close); bottom.Children.Add(_import); bottom.Children.Add(_status);
        _status.VerticalAlignment = VerticalAlignment.Center; _status.MaxWidth = 560;

        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top); DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(top); root.Children.Add(bottom);
        root.Children.Add(new ScrollViewer { Content = new Border { Padding = new Thickness(20, 0), Child = _sections } });
        Content = root;
    }

    private static StackPanel Labelled(string key, Control c)
    {
        var s = new StackPanel { Spacing = 3 };
        s.Children.Add(new TextBlock { Text = Loc.T(key), FontSize = 12, Foreground = PUi.Muted }); s.Children.Add(c);
        return s;
    }

    private void Say(string text, bool error = false) { _status.Text = text; _status.Foreground = error ? PUi.Crit : PUi.Muted; }

    private string CurrentToken()
    {
        var t = _token.Text?.Trim() ?? "";
        if (t.Length == 0 || t.All(c => c == '•')) t = _picker.Chosen?.Token ?? SecretBox.Unprotect(_plan.DevOps?.ProtectedToken) ?? "";
        return t;
    }

    private async Task ConnectAsync()
    {
        if (_busy) return;
        var org = (_org.Text ?? "").Trim(); _tokenValue = CurrentToken();
        if (org.Length == 0 || _tokenValue.Length == 0) { Say(Loc.T("prj.devops.noToken"), true); return; }
        _busy = true; Say(Loc.T("prj.dimp.loading"));
        using var veil = StiloBusy.Show(this, Loc.T("prj.dimp.loading"));
        try
        {
            using var cat = new DevOpsCatalog(org, _tokenValue);
            var names = await cat.ProjectsAsync();
            _projects.Children.Clear(); _projectBoxes.Clear();
            foreach (var n in names) { var cb = new CheckBox { Content = n }; cb.IsCheckedChanged += (_, _) => _load.IsEnabled = _projectBoxes.Any(x => x.Box.IsChecked == true); _projectBoxes.Add((n, cb)); _projects.Children.Add(cb); }
            Say(Loc.T("prj.dimp.pick", names.Count));
            if (_picker.Remember.IsChecked == true && _picker.Chosen == null) { if (ConnectionVault.Remember("azuredevops", org, _tokenValue) is { } note) Say(note); _picker.Reload(); _picker.Remember.IsChecked = false; }
        }
        catch (Exception ex) { Say(Loc.T("prj.dimp.err", ex.Message), true); }
        finally { _busy = false; }
    }

    private async Task LoadSelectedAsync()
    {
        if (_busy) return;
        var org = (_org.Text ?? "").Trim(); var names = _projectBoxes.Where(x => x.Box.IsChecked == true).Select(x => x.Name).ToList();
        _busy = true; _loaded.Clear(); _sections.Children.Clear(); _import.IsEnabled = false;
        using var veil = StiloBusy.Show(this, Loc.T("prj.dimp.loading"));
        try
        {
            using var cat = new DevOpsCatalog(org, _tokenValue);
            foreach (var name in names)
            {
                Say(Loc.T("prj.dimp.loadingProject", name)); veil.Text = Loc.T("prj.dimp.loadingProject", name);
                var store = new AzureDevOpsStore(new DevOpsLink { Organization = org, Project = name, TaskType = "Task", SummaryType = "Feature" }, _tokenValue);
                var items = await Task.Run(() => store.LoadAsync());
                var teams = await cat.TeamsAsync(name);
                var sec = new Section { Name = name, Teams = teams, All = Build(items) };
                _loaded.Add(sec); _sections.Children.Add(Render(sec)); Refilter(sec);
            }
            Say(Loc.T("prj.dimp.ready"));
            _import.IsEnabled = _loaded.Count > 0;
        }
        catch (Exception ex) { Say(Loc.T("prj.dimp.err", ex.Message), true); }
        finally { _busy = false; }
    }

    private static List<Row> Build(IReadOnlyList<RemoteItem> items)
    {
        var rows = items.ToDictionary(i => i.Id, i => new Row { R = i });
        foreach (var r in rows.Values) if (r.R.ParentId is { } p && rows.TryGetValue(p, out var parent) && parent != r) parent.Children.Add(r);
        var roots = rows.Values.Where(r => r.R.ParentId == null || !rows.ContainsKey(r.R.ParentId.Value)).OrderBy(r => r.R.Id).ToList();
        var ordered = new List<Row>(); var seen = new HashSet<int>();
        void Walk(Row r, int d) { if (!seen.Add(r.R.Id)) return; r.Depth = d; ordered.Add(r); foreach (var c in r.Children.OrderBy(c => c.R.Id)) Walk(c, d + 1); }
        foreach (var r in roots) Walk(r, 0);
        return ordered;
    }

    private bool Passes(Section s, Row r)
    {
        if (s.HideDone && r.R.Category is "completed" or "removed") return false;
        if (s.TeamsOn.Count == 0 || (r.R.AssignedToName == null && r.R.AssignedToUnique == null)) return true;
        return s.Teams.Where(t => s.TeamsOn.Contains(t.Name)).SelectMany(t => t.Members).Any(m =>
            string.Equals(m.Name, r.R.AssignedToName, StringComparison.OrdinalIgnoreCase) || (m.Unique != null && string.Equals(m.Unique, r.R.AssignedToUnique, StringComparison.OrdinalIgnoreCase)));
    }

    private void Refilter(Section s)
    {
        s.Visible = s.All.Where(r => Passes(s, r)).ToList();
        s.List.ItemsSource = s.Visible;
        UpdateCount(s);
    }

    private void UpdateCount(Section s)
    {
        var n = s.Visible.Count(r => r.IsChecked);
        s.Count.Text = Loc.T("prj.dimp.selected", n, s.Visible.Count);
        Say(Loc.T("prj.dimp.total", _loaded.Sum(x => x.Visible.Count(r => r.IsChecked))));
    }

    private Control Render(Section s)
    {
        var box = new StackPanel { Spacing = 8 };
        box.Children.Add(new TextBlock { Text = s.Name, FontSize = 17, FontWeight = FontWeight.SemiBold });

        if (s.Teams.Count > 0)
        {
            box.Children.Add(new TextBlock { Text = Loc.T("prj.dimp.teams"), FontSize = 12, Foreground = PUi.Muted });
            var wrap = new WrapPanel();
            foreach (var t in s.Teams)
            {
                var cb = new CheckBox { Content = $"{t.Name} ({t.Members.Count})", Margin = new Thickness(0, 0, 16, 0) };
                cb.IsCheckedChanged += (_, _) => { if (cb.IsChecked == true) s.TeamsOn.Add(t.Name); else s.TeamsOn.Remove(t.Name); Refilter(s); };
                wrap.Children.Add(cb);
            }
            box.Children.Add(wrap);
        }

        var hide = new CheckBox { Content = Loc.T("prj.dimp.hideDone"), IsChecked = true };
        hide.IsCheckedChanged += (_, _) => { s.HideDone = hide.IsChecked == true; Refilter(s); };
        var all = new Button { Content = Loc.T("prj.dimp.all"), Padding = new Thickness(10, 3) }; all.Click += (_, _) => { foreach (var r in s.Visible) r.IsChecked = true; UpdateCount(s); };
        var none = new Button { Content = Loc.T("prj.dimp.none"), Padding = new Thickness(10, 3) }; none.Click += (_, _) => { foreach (var r in s.All) r.IsChecked = false; UpdateCount(s); };
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { hide, all, none, s.Count } };
        s.Count.VerticalAlignment = VerticalAlignment.Center;
        box.Children.Add(bar);

        s.List.ItemTemplate = new FuncDataTemplate<Row>((r, _) =>
        {
            if (r == null) return new Panel();
            var cb = new CheckBox { Margin = new Thickness(r.Depth * 22, 0, 0, 0), MinHeight = 24 };
            cb.Bind(ToggleButton_IsChecked, new Binding(nameof(Row.IsChecked)) { Mode = BindingMode.TwoWay });
            cb.IsCheckedChanged += (_, _) => { if (cb.DataContext is Row row && row.IsChecked == (cb.IsChecked == true)) { Cascade(row, row.IsChecked, s); UpdateCount(s); } };
            var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            line.Children.Add(cb);
            line.Children.Add(new TextBlock { Text = r.R.Type, FontSize = 11, Foreground = PUi.Muted, VerticalAlignment = VerticalAlignment.Center, MinWidth = 70 });
            line.Children.Add(new TextBlock { Text = $"#{r.R.Id}  {r.R.Title}", VerticalAlignment = VerticalAlignment.Center, FontWeight = r.Children.Count > 0 ? FontWeight.SemiBold : FontWeight.Normal });
            line.Children.Add(new TextBlock { Text = r.R.AssignedToName ?? "", FontSize = 11.5, Foreground = PUi.Muted, VerticalAlignment = VerticalAlignment.Center });
            return line;
        });
        s.List.BorderBrush = PUi.Line; s.List.BorderThickness = new Thickness(1);
        box.Children.Add(s.List);
        return box;
    }

    private static readonly AvaloniaProperty<bool?> ToggleButton_IsChecked = Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty;

    private void Cascade(Row r, bool on, Section s)
    {
        foreach (var c in r.Children) if (s.Visible.Contains(c)) { c.IsChecked = on; Cascade(c, on, s); }
    }

    private async void RunImport()
    {
        using var veil = StiloBusy.Show(this, Loc.T("prj.busy.import"));
        await Task.Delay(60);
        var total = 0; var projects = 0;
        foreach (var s in _loaded)
        {
            var chosen = s.Visible.Where(r => r.IsChecked).Select(r => r.R).ToList();
            var people = s.Teams.Where(t => s.TeamsOn.Contains(t.Name)).SelectMany(t => t.Members).DistinctBy(m => m.Name).ToList();
            if (chosen.Count == 0 && people.Count == 0) continue;
            total += DevOpsImport.Apply(_plan, new ImportSelection { ProjectName = s.Name, Items = chosen, People = people });
            projects++;
            foreach (var r in s.All) r.IsChecked = false;
            UpdateCount(s);
        }
        if (total == 0 && projects == 0) { Say(Loc.T("prj.dimp.nothing"), true); return; }
        if (_plan.DevOps == null && _loaded.Count == 1)
            _plan.DevOps = new DevOpsLink { Provider = "azuredevops", Organization = (_org.Text ?? "").Trim(), Project = _loaded[0].Name, TaskType = "Task", SummaryType = "Feature", ProtectedToken = SecretBox.Protect(_tokenValue) };
        Say(Loc.T("prj.dimp.done", total, projects));
        Imported?.Invoke();
    }
}
