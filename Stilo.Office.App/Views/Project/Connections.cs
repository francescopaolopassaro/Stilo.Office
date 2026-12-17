using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.DevOps.Sync;

namespace Stilo.Office.App.Views.Project;

/// <summary>The saved connections of the user, one encrypted file in the data folder (see <see cref="ConnectionStore"/>).</summary>
internal static class ConnectionVault
{
    private static ConnectionStore? _store;
    public static ConnectionStore Store => _store ??= new ConnectionStore(AppData.File("connections.enc"));
    public const string Mask = "••••••••";

    public static string NameFor(string url)
    {
        try { return new Uri(url.Contains("://") ? url : "https://" + url).Host; } catch { return url; }
    }

    /// <summary>Remembers (or updates) the connection with this address and provider. Returns a message for the status line, or null.</summary>
    public static string? Remember(string provider, string url, string token, string extra = "")
    {
        var s = Store;
        if (s.Unreadable) return Loc.T("conn.unreadable");
        var existing = s.All.FirstOrDefault(c => c.Provider == provider && string.Equals(c.Url.TrimEnd('/'), url.TrimEnd('/'), StringComparison.OrdinalIgnoreCase));
        var c = existing ?? new SavedConnection { Provider = provider, Name = NameFor(url) };
        c.Url = url.TrimEnd('/'); c.Token = token; if (extra.Length > 0) c.Extra["project"] = extra;
        s.Save(c);
        return Loc.T("conn.remembered", c.Name);
    }
}

/// <summary>Combo "saved connection" plus the "remember this connection" box, shared by the DevOps windows.</summary>
internal sealed class ConnectionPicker : StackPanel
{
    private readonly ComboBox _combo = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    public CheckBox Remember { get; } = new() { Content = Loc.T("conn.remember") };
    public SavedConnection? Chosen { get; private set; }
    public event Action<SavedConnection>? Picked;

    public ConnectionPicker()
    {
        Spacing = 3;
        Children.Add(new TextBlock { Text = Loc.T("conn.pick"), FontSize = 12, Foreground = PUi.Muted });
        Children.Add(_combo);
        Reload();
        _combo.SelectionChanged += (_, _) =>
        {
            Chosen = (_combo.SelectedItem as ComboBoxItem)?.Tag as SavedConnection;
            if (Chosen != null) { Remember.IsChecked = false; Picked?.Invoke(Chosen); }
        };
    }

    public void Reload()
    {
        _combo.Items.Clear();
        _combo.Items.Add(new ComboBoxItem { Content = Loc.T("conn.none") });
        foreach (var c in ConnectionVault.Store.All) _combo.Items.Add(new ComboBoxItem { Content = c.Name + "  ·  " + c.Url, Tag = c });
        _combo.SelectedIndex = 0;
    }
}

/// <summary>Settings tab: the saved connections (add, edit, test, delete). Everything is stored encrypted.</summary>
internal sealed class ConnectionsPanel : UserControl
{
    private readonly StackPanel _rows = new() { Spacing = 8 };
    private readonly TextBlock _status = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = PUi.Muted };

    public ConnectionsPanel()
    {
        var add = new Button { Content = Loc.T("conn.add"), Background = PUi.Accent, Foreground = Brushes.White, Padding = new Thickness(14, 6), HorizontalAlignment = HorizontalAlignment.Left };
        add.Click += async (_, _) => await EditAsync(new SavedConnection(), isNew: true);
        var root = new DockPanel { Margin = new Thickness(4, 12) };
        var head = new StackPanel { Spacing = 10, Margin = new Thickness(0, 0, 0, 10), Children = { new TextBlock { Text = Loc.T("conn.intro"), TextWrapping = TextWrapping.Wrap, Foreground = PUi.Muted }, add } };
        DockPanel.SetDock(head, Dock.Top); DockPanel.SetDock(_status, Dock.Bottom);
        _status.Margin = new Thickness(0, 8, 0, 0);
        root.Children.Add(head); root.Children.Add(_status);
        root.Children.Add(new ScrollViewer { Content = _rows });
        Content = root;
        Reload();
    }

    private void Reload()
    {
        _rows.Children.Clear();
        var store = ConnectionVault.Store;
        if (store.Unreadable) { _status.Text = Loc.T("conn.unreadable"); _status.Foreground = PUi.Crit; }
        foreach (var c in store.All.ToList())
        {
            var edit = Small(Loc.T("conn.edit")); edit.Click += async (_, _) => await EditAsync(c, isNew: false);
            var test = Small(Loc.T("conn.test")); test.Click += async (_, _) => await TestAsync(c);
            var del = Small(Loc.T("conn.delete")); del.Foreground = PUi.Crit; del.Click += (_, _) => { store.Remove(c.Id); Reload(); };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { edit, test, del } };
            var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = {
                new TextBlock { Text = c.Name, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = Integrations.Get(c.Provider).Name + "  ·  " + c.Url, FontSize = 12, Foreground = PUi.Muted } } };
            var row = new DockPanel { Margin = new Thickness(0, 2) };
            DockPanel.SetDock(buttons, Dock.Right); row.Children.Add(buttons); row.Children.Add(text);
            _rows.Children.Add(new Border { BorderBrush = PUi.Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 6), Child = row });
        }
        if (store.All.Count == 0 && !store.Unreadable) _rows.Children.Add(new TextBlock { Text = Loc.T("conn.empty"), Foreground = PUi.Muted });
    }

    private static Button Small(string text) => new() { Content = text, Padding = new Thickness(10, 4) };

    private async Task EditAsync(SavedConnection c, bool isNew)
    {
        if (ConnectionVault.Store.Unreadable) { _status.Text = Loc.T("conn.unreadable"); return; }
        string name = c.Name, url = c.Url, token = c.Token, provider = c.Provider;
        var providers = Integrations.Providers.Select(p => (p.Name, (object?)p.Id)).ToList();
        var f = new FieldsWindow(isNew ? "conn.addTitle" : "conn.editTitle",
        [
            new Field { Label = "conn.name", Kind = FieldKind.Text, Required = true, Get = () => name, Set = v => name = ((string?)v ?? "").Trim() },
            new Field { Label = "conn.provider", Kind = FieldKind.Combo, Options = providers, Get = () => provider, Set = v => provider = (string?)v ?? "azuredevops" },
            new Field { Label = "conn.url", Kind = FieldKind.Text, Required = true, Get = () => url, Set = v => url = ((string?)v ?? "").Trim() },
            new Field { Label = "conn.token", Kind = FieldKind.Secret, Get = () => token, Set = v => token = ((string?)v ?? "").Trim() },
        ]);
        if (!await PTable.Show(this, f)) return;
        c.Name = name; c.Provider = provider; c.Url = url.TrimEnd('/'); c.Token = token;
        try { ConnectionVault.Store.Save(c); _status.Text = ""; } catch (Exception ex) { _status.Text = Loc.T("conn.testFail", ex.Message); _status.Foreground = PUi.Crit; }
        Reload();
    }

    private async Task TestAsync(SavedConnection c)
    {
        _status.Foreground = PUi.Muted; _status.Text = "";
        try
        {
            using var veil = StiloBusy.Show(this, Loc.T("conn.testing"));
            using var cat = new DevOpsCatalog(c.Url, c.Token);
            var n = (await cat.ProjectsAsync()).Count;
            _status.Text = Loc.T("conn.testOk", c.Name, n);
        }
        catch (Exception ex) { _status.Text = Loc.T("conn.testFail", ex.Message); _status.Foreground = PUi.Crit; }
    }
}
