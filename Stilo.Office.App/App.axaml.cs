using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Stilo.Office.App.Views;

namespace Stilo.Office.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
            if (Mcp.McpSettings.Instance is { Enabled: true, WizardDone: true }) _ = Mcp.McpHost.Instance.StartAsync();
            desktop.Exit += (_, _) => Mcp.McpHost.Instance.StopAsync().GetAwaiter().GetResult();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
