using System.Net;
using System.Net.Sockets;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Stilo.Office.Core;

namespace Stilo.Office.App.Mcp;

/// <summary>Procedura guidata prima dell'attivazione: verifica porta e loopback, spiega/offre il comando del firewall (mai modificato in automatico).</summary>
public sealed partial class McpWizardWindow : Window
{
    public McpWizardWindow()
    {
        InitializeComponent();
        var p = McpSettings.Instance.Port;
        if (OperatingSystem.IsWindows())
        { FwText.Text = Loc.T("mcp.wiz.fw.win"); CmdBox.Text = $"netsh advfirewall firewall add rule name=\"Stilo Office MCP\" dir=in action=allow protocol=TCP localport={p} remoteip=127.0.0.1"; }
        else if (OperatingSystem.IsMacOS())
        { FwText.Text = Loc.T("mcp.wiz.fw.mac"); CmdBox.Text = $"/usr/libexec/ApplicationFirewall/socketfilterfw --getglobalstate   # {Loc.T("mcp.wiz.fw.check")}"; }
        else
        { FwText.Text = Loc.T("mcp.wiz.fw.linux"); CmdBox.Text = $"sudo ufw allow from 127.0.0.1 to any port {p} proto tcp"; }
    }

    protected override void OnOpened(EventArgs e) { base.OnOpened(e); Check(); }

    private void Check()
    {
        var p = McpSettings.Instance.Port; var lines = new List<string>();
        var ok = true;
        try
        {
            var l = new TcpListener(IPAddress.Loopback, p); l.Start();
            var t = Task.Run(() => l.AcceptTcpClient());
            using (var c = new TcpClient()) { ok = c.ConnectAsync(IPAddress.Loopback, p).Wait(2000); }
            l.Stop(); lines.Add("[x] " + string.Format(Loc.T("mcp.wiz.check.port"), p));
            lines.Add((ok ? "[x] " : "[ ] ") + Loc.T("mcp.wiz.check.loop"));
        }
        catch (Exception ex) { ok = false; lines.Add("[ ] " + string.Format(Loc.T("mcp.wiz.check.portbusy"), p, ex.Message)); }
        lines.Add(ok ? Loc.T("mcp.wiz.ok") : Loc.T("mcp.wiz.fail"));
        ChecksText.Text = string.Join(Environment.NewLine, lines);
        ActivateBtn.IsEnabled = ok;
    }

    private async void OnCopy(object? s, RoutedEventArgs e) { if (Clipboard is { } c) await Avalonia.Input.Platform.ClipboardExtensions.SetTextAsync(c, CmdBox.Text ?? ""); }
    private void OnRun(object? s, RoutedEventArgs e) => Check();
    private void OnActivate(object? s, RoutedEventArgs e) { McpSettings.Instance.WizardDone = true; McpSettings.Instance.Save(); Close(true); }
    private void OnCancel(object? s, RoutedEventArgs e) => Close(false);
}
