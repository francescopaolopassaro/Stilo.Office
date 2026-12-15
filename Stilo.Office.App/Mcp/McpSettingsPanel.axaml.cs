using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Stilo.Office.Core;

namespace Stilo.Office.App.Mcp;

/// <summary>Pannello Impostazioni > MCP: attivazione, token, permessi per categoria, cartelle consentite, strumenti, registro chiamate.</summary>
public sealed partial class McpSettingsPanel : UserControl
{
    private bool _loading;
    private static McpSettings S => McpSettings.Instance;

    public McpSettingsPanel()
    {
        InitializeComponent();
        _loading = true;
        EnableSwitch.IsChecked = S.Enabled; PortBox.Value = S.Port; TokenBox.Text = S.Token;
        BuildPolicies(); BuildTools(); RefreshFolders();
        AuditList.ItemsSource = S.Audit.Select(a => $"{a.Time:HH:mm:ss}  {a.Tool}  [{a.Outcome}]  {a.Summary}").ToList();
        S.Audit.CollectionChanged += (_, _) => AuditList.ItemsSource = S.Audit.Select(a => $"{a.Time:HH:mm:ss}  {a.Tool}  [{a.Outcome}]  {a.Summary}").ToList();
        _loading = false;
        RefreshStatus();
        McpHost.Instance.StateChanged += () => Avalonia.Threading.Dispatcher.UIThread.Post(RefreshStatus);
    }

    private void RefreshStatus() => StatusText.Text = McpHost.Instance.IsRunning
        ? string.Format(Loc.T("mcp.status.on"), McpHost.Instance.Url)
        : McpHost.Instance.LastError is { } e ? string.Format(Loc.T("mcp.status.err"), e) : Loc.T("mcp.status.off");

    private void BuildPolicies()
    {
        PolicyRows.Children.Clear();
        foreach (var cat in Enum.GetValues<McpCategory>())
        {
            var combo = new ComboBox { Width = 170 };
            foreach (var p in Enum.GetValues<McpPolicy>()) combo.Items.Add(new ComboBoxItem { Content = Loc.T("mcp.policy." + p.ToString().ToLowerInvariant()), Tag = p });
            combo.SelectedIndex = (int)S.PolicyOf(cat);
            combo.SelectionChanged += (_, _) => { if (_loading || combo.SelectedItem is not ComboBoxItem { Tag: McpPolicy p }) return; S.Policies[cat] = p; S.Save(); };
            var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 10 };
            row.Children.Add(new TextBlock { Text = Loc.T("mcp.cat." + cat.ToString().ToLowerInvariant()), Width = 230, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
            row.Children.Add(combo); PolicyRows.Children.Add(row);
        }
    }

    private void BuildTools()
    {
        ToolRows.Children.Clear();
        foreach (var (name, info) in McpPermissions.Tools.OrderBy(t => t.Value.cat).ThenBy(t => t.Key))
        {
            var cb = new CheckBox { Content = $"{info.title}  ({name})  ·  {Loc.T("mcp.cat." + info.cat.ToString().ToLowerInvariant())}", IsChecked = !S.DisabledTools.Contains(name) };
            cb.IsCheckedChanged += (_, _) => { if (_loading) return; if (cb.IsChecked == true) S.DisabledTools.Remove(name); else S.DisabledTools.Add(name); S.Save(); };
            ToolRows.Children.Add(cb);
        }
    }

    private void RefreshFolders() => FolderList.ItemsSource = S.AllowedFolders.ToList();

    private async void OnEnableChanged(object? s, RoutedEventArgs e)
    {
        if (_loading) return;
        if (EnableSwitch.IsChecked == true && !S.WizardDone && TopLevel.GetTopLevel(this) is Window w && !await new McpWizardWindow().ShowDialog<bool>(w))
        { _loading = true; EnableSwitch.IsChecked = false; _loading = false; return; }
        S.Enabled = EnableSwitch.IsChecked == true; S.Save();
        if (S.Enabled) await McpHost.Instance.StartAsync(); else await McpHost.Instance.StopAsync();
        RefreshStatus();
    }

    private async void OnPortChanged(object? s, NumericUpDownValueChangedEventArgs e)
    {
        if (_loading || PortBox.Value is not { } v) return;
        S.Port = (int)v; S.Save();
        if (McpHost.Instance.IsRunning) { await McpHost.Instance.StopAsync(); await McpHost.Instance.StartAsync(); }
        RefreshStatus();
    }

    private async void OnCopyToken(object? s, RoutedEventArgs e) { if (TopLevel.GetTopLevel(this)?.Clipboard is { } c) await Avalonia.Input.Platform.ClipboardExtensions.SetTextAsync(c, S.Token); ResultText.Text = Loc.T("mcp.copied"); }

    private async void OnNewToken(object? s, RoutedEventArgs e)
    {
        S.Token = McpSettings.NewToken(); S.Save(); TokenBox.Text = S.Token; ResultText.Text = Loc.T("mcp.token.renewed");
        if (McpHost.Instance.IsRunning) { await McpHost.Instance.StopAsync(); await McpHost.Instance.StartAsync(); }
    }

    private async void OnCopyConfig(object? s, RoutedEventArgs e)
    {
        var json = "{\n  \"mcpServers\": {\n    \"stilo-office\": {\n      \"type\": \"http\",\n      \"url\": \"" + McpHost.Instance.Url + "\",\n      \"headers\": { \"Authorization\": \"Bearer " + S.Token + "\" }\n    }\n  }\n}";
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } c) await Avalonia.Input.Platform.ClipboardExtensions.SetTextAsync(c, json);
        ResultText.Text = Loc.T("mcp.copied");
    }

    private async void OnAddFolder(object? s, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } sp) return;
        var r = await sp.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false });
        if (r.Count > 0 && r[0].TryGetLocalPath() is { } p && !S.AllowedFolders.Contains(p)) { S.AllowedFolders.Add(p); S.Save(); RefreshFolders(); }
    }

    private void OnRemoveFolder(object? s, RoutedEventArgs e)
    {
        if (FolderList.SelectedItem is string p) { S.AllowedFolders.Remove(p); S.Save(); RefreshFolders(); }
    }
}
