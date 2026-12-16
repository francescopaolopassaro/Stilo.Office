using Avalonia.Controls;
using Avalonia.Interactivity;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views;

/// <summary>Home nativa (Avalonia): hero, card dei moduli, nuovo documento, apri file, recenti.</summary>
public partial class HomeView : UserControl
{
    public HomeView()
    {
        InitializeComponent();
        FooterText.Text = "Stilo Office " + AppInfo.Version;
        OfficeRecents.Changed += OnRecentsChanged;
        Loc.Instance.Changed += OnRecentsChanged;
        InitTemplates();
        RefreshRecents();
    }

    private void OnRecentsChanged() => Avalonia.Threading.Dispatcher.UIThread.Post(RefreshRecents);

    /// <summary>Ricostruisce la card «Aperti di recente» (max 6, solo file ancora esistenti).</summary>
    private void RefreshRecents()
    {
        var items = OfficeRecents.Items.Where(File.Exists).Take(6).ToList();
        RecentCard.IsVisible = items.Count > 0;
        RecentCount.Text = items.Count == 1 ? Loc.T("home.recent.one") : Loc.T("home.recent.count", items.Count);
        RecentPanel.Children.Clear();

        foreach (var path in items)
        {
            var target = path;
            var ext = Path.GetExtension(path).ToLowerInvariant();
            var (c1, c2, label) = ext switch
            {
                ".xlsx" or ".xlsm" or ".xltx" or ".csv" or ".tsv" => ("#7FB69A", "#2F7A5C", "XLS"),
                ".pptx" or ".potx" => ("#E7A66A", "#B4602A", "PPT"),
                ".pdf" => ("#D98282", "#A33A3A", "PDF"),
                ".vsdx" or ".vsd" or ".vdx" or ".vssx" or ".vstx" or ".mmd" or ".mermaid" or ".sdi" => ("#B79BF0", "#6D3FD6", "DGM"),
                ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".tga" or ".tif" or ".tiff" or ".psd" or ".sip" => ("#E3C06B", "#9C7434", "IMG"),
                _ => ("#D9B25F", "#9C7434", ext.TrimStart('.').ToUpperInvariant() is { Length: > 0 and <= 4 } e ? e : "DOC"),
            };

            var badge = new Border
            {
                Width = 40, Height = 40, CornerRadius = new Avalonia.CornerRadius(12),
                Background = new Avalonia.Media.LinearGradientBrush
                {
                    StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative),
                    EndPoint = new Avalonia.RelativePoint(1, 1, Avalonia.RelativeUnit.Relative),
                    GradientStops =
                    {
                        new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse(c1), 0),
                        new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse(c2), 1),
                    },
                },
                Child = new TextBlock
                {
                    Text = label, FontSize = 10.5, FontWeight = Avalonia.Media.FontWeight.Bold,
                    Foreground = Avalonia.Media.Brushes.White,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                },
            };

            var name = new TextBlock { Text = Path.GetFileName(path), Classes = { "rname" } };
            var dir = new TextBlock { Text = Path.GetDirectoryName(path), Classes = { "rsub" } };
            var when = new TextBlock
            {
                Text = Describe(File.GetLastWriteTime(path)),
                Classes = { "rsub" },
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            };

            var texts = new StackPanel { Spacing = 1, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Children = { name, dir } };
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
            Grid.SetColumn(texts, 1);
            Grid.SetColumn(when, 2);
            grid.Children.Add(badge);
            grid.Children.Add(texts);
            grid.Children.Add(when);

            var button = new Button { Classes = { "recent" }, Content = grid };
            Avalonia.Controls.ToolTip.SetTip(button, path);
            button.Click += (_, _) => (Window.GetTopLevel(this) as MainWindow)?.OpenPath(target);
            RecentPanel.Children.Add(button);
        }
    }

    private static string Describe(DateTime t)
    {
        var d = DateTime.Now - t;
        if (d.TotalMinutes < 1) return "ora";
        if (d.TotalHours < 1) return (int)d.TotalMinutes + " min fa";
        if (d.TotalDays < 1) return (int)d.TotalHours + " h fa";
        if (d.TotalDays < 2) return "ieri";
        if (d.TotalDays < 7) return (int)d.TotalDays + " giorni fa";
        return t.ToString("d MMM yyyy");
    }

    private void OnCardClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: string name }) return;
        if (Enum.TryParse<OfficeModule>(name, out var module) && module != OfficeModule.Home)
        {
            if (module == OfficeModule.Images && TopLevel.GetTopLevel(this) is MainWindow mw) { mw.RequestNewImage(); return; }
            OfficeShellState.Instance.NewSession(module);
        }
    }

    private void OnNewClick(object? sender, RoutedEventArgs e) =>
        (Window.GetTopLevel(this) as MainWindow)?.RequestNewDocument();

    private void OnOpenClick(object? sender, RoutedEventArgs e) =>
        (Window.GetTopLevel(this) as MainWindow)?.RequestOpenFile();
}
