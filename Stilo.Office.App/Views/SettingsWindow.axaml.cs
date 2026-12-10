using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Stilo.Office.App.Systems;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views;

/// <summary>Impostazioni generali + gestione delle associazioni file per il sistema operativo.</summary>
public partial class SettingsWindow : Window
{
    /// <summary>Tab iniziale: 0 = Generale, 1 = Associazioni file.</summary>
    public int StartTab { get; set; }

    public SettingsWindow()
    {
        InitializeComponent();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        if (StartTab >= 0 && StartTab < Tabs.ItemCount) Tabs.SelectedIndex = StartTab;

        var asm = Assembly.GetExecutingAssembly();
        VersionText.Text = AppInfo.Version;
        ExeText.Text = Environment.ProcessPath ?? asm.Location;
        PlatformText.Text = FileAssociations.PlatformName;
        FormatsText.Text = string.Join("  ", FileFormats.AllExtensions);
        InstructionsText.Text = FileAssociations.Instructions;

        RefreshStatus();
    }

    private void RefreshStatus()
    {
        var status = FileAssociations.GetStatus();
        StatusText.Text = string.Join(Environment.NewLine, status.Select(kv =>
            (kv.Value ? "[x] " : "[ ] ") + kv.Key.PadRight(10) + (kv.Value ? Loc.T("settings.assoc.yes") : Loc.T("settings.assoc.no"))));
    }

    private void OnWizard(object? sender, RoutedEventArgs e) =>
        new SetupWizardWindow().ShowDialog(this);

    private void OnInstall(object? sender, RoutedEventArgs e)
    {
        ResultText.Text = FileAssociations.Install();
        RefreshStatus();
    }

    private void OnRemove(object? sender, RoutedEventArgs e)
    {
        ResultText.Text = FileAssociations.Remove();
        RefreshStatus();
    }
}
