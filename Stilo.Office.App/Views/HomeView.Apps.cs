using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Path = Avalonia.Controls.Shapes.Path;

namespace Stilo.Office.App.Views;

/// <summary>Home in modalità «Nuovo documento»: stessa pagina, ma al posto dei modelli l'elenco delle app.</summary>
public partial class HomeView
{
    private static readonly (OfficeModule m, string tag, string title, string desc, string cls, string icon)[] Apps =
    [
        (OfficeModule.Writer, "tag.writer", "Writer", "mod.writer.desc", "ico-writer", "M12 20h9 M16.5 3.5a2.121 2.121 0 0 1 3 3L7 19l-4 1 1-4Z"),
        (OfficeModule.Calc, "tag.calc", "Calc", "mod.calc.desc", "ico-calc", "M3 5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2Z M3 9h18 M3 15h18 M9 3v18"),
        (OfficeModule.Presentations, "tag.presentations", "mod.presentations", "mod.presentations.desc", "ico-presentations", "M2 3h20 M21 3v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V3 M8 21l4-4 4 4"),
        (OfficeModule.Pdf, "tag.pdf", "Pdf", "mod.pdf.desc", "ico-pdf", "M15 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V7Z M14 2v4a2 2 0 0 0 2 2h4 M10 9H8 M16 13H8 M16 17H8"),
        (OfficeModule.Diagrams, "tag.diagrams", "mod.diagrams", "mod.diagrams.desc", "ico-diagrams", "M9 3h6v5H9z M3 16h6v5H3z M15 16h6v5h-6z M12 8v4 M6 16v-4h12v4"),
        (OfficeModule.Images, "tag.images", "mod.images", "mod.images.desc", "ico-images", "M3 5h18v14H3z M3 16l5-5 4 4 3-3 6 6 M15.5 9.5a1.5 1.5 0 100-3 1.5 1.5 0 000 3z"),
        (OfficeModule.Project, "tag.project", "mod.project", "mod.project.desc", "ico-calc", "M3 5h18 M3 12h18 M3 19h18 M5 3v4 M5 10v4 M5 17v4 M9 5h8 M12 12h8 M7 19h6"),
        (OfficeModule.Calendar, "tag.calendar", "mod.calendar", "mod.calendar.desc", "ico-images", "M3 6a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2Z M16 2v4 M8 2v4 M3 10h18 M8 14h.01 M12 14h.01 M16 14h.01"),
    ];

    /// <summary>Mostra l'elenco delle app al posto dei modelli.</summary>
    public void ShowAppPicker()
    {
        BuildApps(); HeroActions.IsVisible = false; TplSection.IsVisible = false; AppsSection.IsVisible = true;
    }

    /// <summary>Torna alla galleria dei modelli.</summary>
    public void ShowTemplates() { AppsSection.IsVisible = false; HeroActions.IsVisible = true; TplSection.IsVisible = true; }

    private void OnAppsBack(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowTemplates();

    private static string L(string key) => key.Contains('.') ? Loc.T(key) : key;

    private void BuildApps()
    {
        AppsPanel.Children.Clear();
        foreach (var (m, tag, title, desc, cls, icon) in Apps)
        {
            var mod = m;
            var ico = new Border { Margin = new Thickness(0, 0, 0, 18) };
            ico.Classes.Add("ico"); ico.Classes.Add(cls);
            ico.Child = new Path { Width = 22, Height = 22, Stretch = Stretch.Uniform, Fill = Brushes.Transparent, Data = Geometry.Parse(icon) };
            var sp = new StackPanel();
            sp.Children.Add(ico);
            sp.Children.Add(new TextBlock { Text = Loc.T(tag), Classes = { "cardtag" } });
            sp.Children.Add(new TextBlock { Text = L(title), Classes = { "cardtitle" } });
            sp.Children.Add(new TextBlock { Text = Loc.T(desc), Classes = { "carddesc" } });
            sp.Children.Add(new TextBlock { Text = Loc.T("home.go"), Classes = { "cardgo" } });
            var b = new Button { Classes = { "card" }, Margin = new Thickness(12), Content = sp, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
            b.Click += (_, _) =>
            {
                if (mod == OfficeModule.Images && TopLevel.GetTopLevel(this) is MainWindow mw) { ShowTemplates(); mw.RequestNewImage(); return; }
                ShowTemplates(); if (mod == OfficeModule.Calendar) OfficeShellState.Instance.ActivateOrCreate(mod); else OfficeShellState.Instance.NewSession(mod);
            };
            AppsPanel.Children.Add(b);
        }
    }
}
