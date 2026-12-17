using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views.Project;

/// <summary>Chiede con quanto anticipo avvisare quando un'attività viene riportata sul Calendario.</summary>
public sealed class CalendarSendWindow : Window
{
    /// <summary>Anticipi proposti, in minuti (null = nessun promemoria).</summary>
    private static readonly (string key, int? minutes)[] Leads =
    [
        ("prj.remind.none", null), ("prj.remind.start", 0), ("prj.remind.1d", 1440), ("prj.remind.2d", 2880), ("prj.remind.1w", 10080),
    ];

    private readonly ComboBox _lead = new() { HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>Minuti di anticipo scelti (null = nessun promemoria); valido dopo la chiusura con OK.</summary>
    public int? Minutes => Leads[Math.Max(0, _lead.SelectedIndex)].minutes;

    public CalendarSendWindow(string taskName, bool alreadySent)
    {
        Title = Loc.T("prj.toCalendar.title");
        Width = 420; SizeToContent = SizeToContent.Height; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = PUi.Bg;
        foreach (var (key, _) in Leads) _lead.Items.Add(Loc.T(key));
        _lead.SelectedIndex = 2;

        var panel = new StackPanel { Spacing = 10, Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock { Text = taskName, FontSize = 15, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        if (alreadySent) panel.Children.Add(new TextBlock { Text = Loc.T("prj.toCalendar.update"), FontSize = 12, Foreground = PUi.Muted, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = Loc.T("prj.toCalendar.remind"), FontSize = 12, Foreground = PUi.Muted });
        panel.Children.Add(_lead);
        var ok = new Button { Content = Loc.T("btn.ok"), IsDefault = true, MinWidth = 84, Background = PUi.Accent, Foreground = Brushes.White, HorizontalContentAlignment = HorizontalAlignment.Center };
        var cancel = new Button { Content = Loc.T("btn.cancel"), IsCancel = true, MinWidth = 84, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Click += (_, _) => Close(true);
        cancel.Click += (_, _) => Close(false);
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0), Children = { ok, cancel } });
        Content = panel;
    }
}
