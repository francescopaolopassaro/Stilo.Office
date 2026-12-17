using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.DevOps.Sync;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Collegamento con Azure DevOps: connessione (token personale), confronto fra piano e work item e scelta, con caselle, di cosa ricevere e cosa inviare.</summary>
internal sealed class DevOpsWindow : Window
{
    private readonly ProjectPlan _plan;
    private readonly TextBox _org = new() { Watermark = "https://dev.azure.com/organization" };
    private readonly TextBox _project = new(), _team = new(), _area = new(), _taskType = new(), _summaryType = new();
    private readonly TextBox _token = new() { PasswordChar = '•' };
    private readonly CheckBox _dates = new();
    private readonly TextBlock _status = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = PUi.Muted };
    private readonly StackPanel _list = new() { Spacing = 0 };
    private readonly Button _apply = new() { IsEnabled = false };
    private List<SyncItem> _items = new();
    private IReadOnlyList<RemoteItem> _remote = Array.Empty<RemoteItem>();
    private IWorkItemStore? _store;
    private readonly ComboBox _provider = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private string? _protected;
    private readonly ConnectionPicker _picker = new();
    private bool _busy;

    public event Action? Applied;

    public DevOpsWindow(ProjectPlan plan)
    {
        _plan = plan;
        Title = Loc.T("prj.devops.title");
        Width = 1020; Height = 720; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = PUi.Bg;
        var l = plan.DevOps ?? new DevOpsLink();
        _org.Text = l.Organization; _project.Text = l.Project; _team.Text = l.Team; _area.Text = l.AreaPath; _taskType.Text = l.TaskType; _summaryType.Text = l.SummaryType; _dates.IsChecked = l.SyncDates;
        _protected = l.ProtectedToken;
        foreach (var pr in Integrations.Providers) _provider.Items.Add(new ComboBoxItem { Content = pr.Name, Tag = pr.Id });
        _provider.SelectedIndex = Math.Max(0, Integrations.Providers.ToList().FindIndex(x => x.Id == l.Provider));
        _provider.SelectionChanged += (_, _) => _org.Watermark = Integrations.Get(ProviderId()).UrlHint;
        _org.Watermark = Integrations.Get(l.Provider).UrlHint;
        _token.Text = Integrations.Get(l.Provider) != null && SecretBox.Unprotect(_protected) != null ? "••••••••" : "";

        var form = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto"), ColumnSpacing = 12, RowSpacing = 8 };
        void Put(Control c, int col, int row, int span = 1) { Grid.SetColumn(c, col); Grid.SetRow(c, row); Grid.SetColumnSpan(c, span); form.Children.Add(c); }
        Put(F("prj.devops.provider", _provider), 0, 0);
        Put(F("prj.devops.org", _org), 1, 0);
        Put(F("prj.devops.token", _token), 2, 0);
        Put(F("prj.devops.project", _project), 0, 1);
        Put(F("prj.devops.team", _team), 1, 1);
        Put(F("prj.devops.area", _area), 2, 1);
        Put(F("prj.devops.taskType", _taskType), 0, 2);
        Put(F("prj.devops.summaryType", _summaryType), 1, 2);
        _dates.Content = Loc.T("prj.devops.dates"); Put(new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Children = { _dates } }, 2, 2);

        var help = new TextBlock { Text = Loc.T("prj.devops.tokenHelp"), FontSize = 11.5, Foreground = PUi.Muted, TextWrapping = TextWrapping.Wrap };
        var compare = new Button { Content = Loc.T("prj.devops.compare"), Background = PUi.Accent, Foreground = Brushes.White, Padding = new Thickness(16, 6) };
        compare.Click += async (_, _) => await CompareAsync();
        var forget = new Button { Content = Loc.T("prj.devops.forget"), Padding = new Thickness(12, 6) };
        forget.Click += (_, _) => { _protected = null; if (_plan.DevOps != null) _plan.DevOps.ProtectedToken = null; _token.Text = ""; _status.Text = Loc.T("prj.devops.forgotten"); Applied?.Invoke(); };
        _picker.Picked += c => { _org.Text = c.Url; _token.Text = ConnectionVault.Mask; _protected = null; if (c.Extra.TryGetValue("project", out var pj) && string.IsNullOrWhiteSpace(_project.Text)) _project.Text = pj; var i = Integrations.Providers.ToList().FindIndex(x => x.Id == c.Provider); if (i >= 0) _provider.SelectedIndex = i; };
        var top = new StackPanel { Spacing = 8, Margin = new Thickness(20, 16, 20, 8), Children = { _picker, form, _picker.Remember, help, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { compare, forget } }, _status } };

        // elenco
        var selAll = new Button { Content = Loc.T("prj.devops.selectIn"), Padding = new Thickness(10, 4) };
        selAll.Click += (_, _) => { foreach (var i in _items.Where(i => i.CanReceive && i.Kind != SyncKind.Conflict)) i.Receive = true; Render(); };
        var selOut = new Button { Content = Loc.T("prj.devops.selectOut"), Padding = new Thickness(10, 4) };
        selOut.Click += (_, _) => { foreach (var i in _items.Where(i => i.CanSend && i.Kind != SyncKind.Conflict)) i.Send = true; Render(); };
        var none = new Button { Content = Loc.T("prj.devops.selectNone"), Padding = new Thickness(10, 4) };
        none.Click += (_, _) => { foreach (var i in _items) { i.Receive = false; i.Send = false; } Render(); };
        _apply.Content = Loc.T("prj.devops.apply"); _apply.Background = PUi.Accent; _apply.Foreground = Brushes.White; _apply.Padding = new Thickness(18, 6);
        _apply.Click += async (_, _) => await ApplyAsync();
        var close = new Button { Content = Loc.T("prj.docs.close"), Padding = new Thickness(14, 6) };
        close.Click += (_, _) => Close(true);
        var bottom = new DockPanel { Margin = new Thickness(20, 8, 20, 16), LastChildFill = false };
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { selAll, selOut, none } };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _apply, close } };
        DockPanel.SetDock(left, Dock.Left); DockPanel.SetDock(right, Dock.Right);
        bottom.Children.Add(left); bottom.Children.Add(right);

        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top); DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(top); root.Children.Add(bottom);
        root.Children.Add(new Border { Margin = new Thickness(20, 0), BorderBrush = PUi.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Background = Brushes.White, Child = new ScrollViewer { Content = _list } });
        Content = root;
        Render();
    }

    private static StackPanel F(string key, Control c)
    {
        var s = new StackPanel { Spacing = 3 };
        s.Children.Add(new TextBlock { Text = Loc.T(key), FontSize = 12, Foreground = PUi.Muted });
        s.Children.Add(c);
        return s;
    }

    private string ProviderId() => (_provider.SelectedItem as ComboBoxItem)?.Tag as string ?? "azuredevops";

    private DevOpsLink Collect() => new()
    {
        Provider = ProviderId(), ProtectedToken = _protected,
        Organization = (_org.Text ?? "").Trim().TrimEnd('/'), Project = (_project.Text ?? "").Trim(), Team = Nz(_team.Text), AreaPath = Nz(_area.Text),
        TaskType = Nz(_taskType.Text) ?? "Task", SummaryType = Nz(_summaryType.Text) ?? "Feature", SyncDates = _dates.IsChecked == true, LastSync = _plan.DevOps?.LastSync,
    };
    private static string? Nz(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private BusyHandle? _veil;
    private void Busy(bool on, string? text = null) { _busy = on; if (on) { _veil?.Dispose(); _veil = StiloBusy.Show(this, text); } else { _veil?.Dispose(); _veil = null; } _apply.IsEnabled = !on && _items.Any(i => i.Receive || i.Send); if (text != null) { _status.Text = text; _status.Foreground = PUi.Muted; } }
    private void Fail(string text) { _status.Text = text; _status.Foreground = PUi.Crit; }

    private async Task CompareAsync()
    {
        if (_busy) return;
        var link = Collect();
        if (link.Organization.Length == 0) { Fail(Loc.T("prj.devops.missingUrl")); return; }
        if (link.Project.Length == 0) { Fail(Loc.T("prj.devops.missingProject")); _project.Focus(); return; }
        var token = _token.Text ?? "";
        if (token.Length == 0 || token.All(c => c == '•')) token = _picker.Chosen?.Token ?? SecretBox.Unprotect(_protected) ?? "";
        if (token.Length == 0) { Fail(Loc.T("prj.devops.noToken")); return; }
        Busy(true, Loc.T("prj.devops.connecting"));
        try
        {
            _store = Integrations.Get(link.Provider).Connect(link, token);
            _remote = await _store.LoadAsync();
            link.ProtectedToken = _protected = SecretBox.Protect(token);
            _plan.DevOps = link;
            _items = DevOpsSync.Compare(_plan, _remote);
            _status.Text = Loc.T("prj.devops.loaded", _remote.Count, _items.Count);
            _status.Foreground = PUi.Muted;
            if (_picker.Remember.IsChecked == true && _picker.Chosen == null) { var note = ConnectionVault.Remember(link.Provider, link.Organization, token, link.Project); _picker.Reload(); _picker.Remember.IsChecked = false; if (note != null) _status.Text += "  " + note; }
            Applied?.Invoke();
        }
        catch (Exception ex) { _items = new(); Fail(Loc.T("prj.devops.error", ex.Message)); }
        finally { Busy(false); Render(); }
    }

    private async Task ApplyAsync()
    {
        if (_busy || _store == null) return;
        var chosen = _items.Count(i => i.Receive || i.Send);
        if (chosen == 0) return;
        Busy(true, Loc.T("prj.devops.applying"));
        try
        {
            var r = await DevOpsSync.ApplyAsync(_plan, _items, _remote, _store);
            Applied?.Invoke();
            // rilegge e riconfronta: quello che resta è ciò che l'utente non ha scelto
            _remote = await _store.LoadAsync();
            _items = DevOpsSync.Compare(_plan, _remote);
            var msg = Loc.T("prj.devops.done", r.Received, r.Sent + r.CreatedRemote);
            if (r.Errors.Count > 0) { Fail(msg + "  " + Loc.T("prj.devops.errors", r.Errors.Count) + ": " + string.Join(" · ", r.Errors.Take(3))); }
            else { _status.Text = msg; _status.Foreground = PUi.Muted; }
        }
        catch (Exception ex) { Fail(Loc.T("prj.devops.error", ex.Message)); }
        finally { Busy(false); Render(); }
    }

    private const string W = "96,96,*,2.2*";

    private void Render()
    {
        _list.Children.Clear();
        _apply.IsEnabled = !_busy && _items.Any(i => i.Receive || i.Send);
        _list.Children.Add(Row(Hd(Loc.T("prj.devops.colIn")), Hd(Loc.T("prj.devops.colOut")), Hd(Loc.T("prj.devops.colItem")), Hd(Loc.T("prj.devops.colWhat")), header: true));
        if (_items.Count == 0)
        {
            _list.Children.Add(new TextBlock { Text = Loc.T(_remote.Count == 0 && _plan.DevOps == null ? "prj.devops.hint" : "prj.devops.inSync"), Foreground = PUi.Muted, Margin = new Thickness(14, 12), FontSize = 13 });
            return;
        }
        foreach (var it in _items.OrderBy(i => i.Kind).ThenBy(i => i.Title))
        {
            var rcv = Chk(it.CanReceive, it.Receive, v => { it.Receive = v; if (v && it.Kind == SyncKind.Conflict) it.Send = false; Render(); });
            var snd = Chk(it.CanSend, it.Send, v => { it.Send = v; if (v && it.Kind == SyncKind.Conflict) it.Receive = false; Render(); });
            var (kind, color) = it.Kind switch
            {
                SyncKind.NewRemote => (Loc.T("prj.devops.kind.newRemote"), "#1F6FD6"),
                SyncKind.NewLocal => (Loc.T("prj.devops.kind.newLocal"), "#2F7D3E"),
                SyncKind.Conflict => (Loc.T("prj.devops.kind.conflict"), "#C0392B"),
                _ => (Loc.T("prj.devops.kind.changed"), "#D9822B"),
            };
            var name = new StackPanel { Spacing = 2, Margin = new Thickness(0, 6), VerticalAlignment = VerticalAlignment.Center };
            name.Children.Add(new TextBlock { Text = it.Title, FontSize = 13.5, FontWeight = FontWeight.SemiBold, Foreground = PUi.Ink, TextTrimming = TextTrimming.CharacterEllipsis });
            var sub = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            sub.Children.Add(new Border { Background = PUi.Br(color, 0.14), CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 1), Child = new TextBlock { Text = kind, FontSize = 11, Foreground = PUi.Br(color), FontWeight = FontWeight.SemiBold } });
            if (it.Remote != null) sub.Children.Add(new TextBlock { Text = $"#{it.Remote.Id} · {it.Remote.Type} · {it.Remote.State}", FontSize = 11.5, Foreground = PUi.Muted });
            name.Children.Add(sub);
            var what = new StackPanel { Spacing = 1, Margin = new Thickness(0, 6), VerticalAlignment = VerticalAlignment.Center };
            if (it.Kind == SyncKind.NewRemote) what.Children.Add(new TextBlock { Text = Loc.T("prj.devops.willAdd"), FontSize = 12.5, Foreground = PUi.Muted });
            else if (it.Kind == SyncKind.NewLocal) what.Children.Add(new TextBlock { Text = Loc.T("prj.devops.willCreate", it.Task!.IsSummary ? _plan.DevOps?.SummaryType : _plan.DevOps?.TaskType), FontSize = 12.5, Foreground = PUi.Muted });
            else foreach (var f in it.Fields)
                    what.Children.Add(new TextBlock
                    {
                        Text = $"{Loc.T("prj.devops.field." + f.Field.ToString().ToLowerInvariant())}:  {Loc.T("prj.devops.plan")} {Show(f, true)}  ↔  DevOps {Show(f, false)}" + (f.LocalChanged && f.RemoteChanged ? "  ⚠" : f.LocalChanged ? "  →" : "  ←"),
                        FontSize = 12.5, Foreground = PUi.Ink, TextTrimming = TextTrimming.CharacterEllipsis,
                    });
            _list.Children.Add(Row(rcv, snd, name, what, header: false));
        }
    }

    private static string Show(FieldChange f, bool local)
    {
        var v = local ? f.Local : f.Remote;
        return f.Field == SyncField.Status ? Loc.T("prj.devops.cat." + v) : v;
    }

    private static Control Hd(string t) => new TextBlock { Text = t, FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = PUi.Muted, VerticalAlignment = VerticalAlignment.Center };

    private static Control Chk(bool can, bool value, Action<bool> set)
    {
        var c = new CheckBox { IsChecked = value, IsEnabled = can, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = can ? 1 : 0.25 };
        c.IsCheckedChanged += (_, _) => set(c.IsChecked == true);
        return c;
    }

    private static Control Row(Control a, Control b, Control c, Control d, bool header)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(W), MinHeight = header ? 30 : 44 };
        g.Children.Add(a); Grid.SetColumn(b, 1); g.Children.Add(b); Grid.SetColumn(c, 2); g.Children.Add(c); Grid.SetColumn(d, 3); g.Children.Add(d);
        a.HorizontalAlignment = HorizontalAlignment.Center; b.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border { BorderBrush = PUi.Line, BorderThickness = new Thickness(0, 0, 0, 1), Background = header ? PUi.Br("#F3F4F6") : Brushes.Transparent, Padding = new Thickness(6, 0), Child = g };
    }
}
