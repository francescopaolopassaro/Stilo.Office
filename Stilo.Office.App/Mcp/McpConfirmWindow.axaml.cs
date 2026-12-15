using Avalonia.Controls;
using Avalonia.Interactivity;
using Stilo.Office.Core;

namespace Stilo.Office.App.Mcp;

/// <summary>Conferma di una chiamata MCP: nega, consenti una volta, consenti per questa sessione.</summary>
public sealed partial class McpConfirmWindow : Window
{
    public McpConfirmWindow() : this("tool", "Tool", McpCategory.Read, "") { }

    public McpConfirmWindow(string tool, string title, McpCategory cat, string summary)
    {
        InitializeComponent();
        HeadText.Text = Loc.T("mcp.confirm.head");
        ToolText.Text = title + "  (" + tool + ")";
        CatText.Text = Loc.T("mcp.cat." + cat.ToString().ToLowerInvariant());
        ArgsText.Text = summary; ArgsText.IsVisible = summary.Length > 0;
    }

    private void OnDeny(object? s, RoutedEventArgs e) => Close(0);
    private void OnOnce(object? s, RoutedEventArgs e) => Close(1);
    private void OnSession(object? s, RoutedEventArgs e) => Close(2);
}
