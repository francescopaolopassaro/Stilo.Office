using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Stilo.Office.Core;
using Stilo.Office.Core.Calendar;

namespace Stilo.Office.App.Views.Calendar;

/// <summary>Finestra del promemoria: titolo, quando, luogo e — se presenti — pulsanti per aprire il link e il documento, più rinvio.</summary>
public sealed class ReminderPopup : Window
{
    private static readonly List<ReminderPopup> Open = [];
    private static readonly int[] SnoozeOptions = [5, 10, 15, 30, 60, 120, 1440];

    /// <summary>Impostata dalla finestra principale: porta in primo piano il calendario.</summary>
    public static Action? OpenCalendar { get; set; }

    public static void Show(ReminderItem item)
    {
        var s = CalendarSettings.Current;
        Dispatcher.UIThread.Post(() =>
        {
            if (s.ReminderPopup) new ReminderPopup(item, s).Show();
            if (s.ReminderSound) Sound();
            if (s.ReminderSystemNotification) SystemNotify(item);
        });
    }

    private ReminderPopup(ReminderItem item, CalendarSettings s)
    {
        var col = CalUi.ColorOf(item.Color, s.DefaultColor);
        Title = Loc.T("cal.rem.title");
        Width = 430; SizeToContent = SizeToContent.Height; CanResize = false; Topmost = true;
        Background = CalUi.Panel; WindowStartupLocation = WindowStartupLocation.Manual; CalTheme.ApplyAccent(this);

        var title = new TextBlock { Text = item.Title, FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = CalUi.Ink };
        var when = new TextBlock { Text = WhenText(item, s), FontSize = 13, Foreground = CalUi.Muted, TextWrapping = TextWrapping.Wrap };
        var head = new TextBlock { Text = (item.IsTask ? Loc.T("cal.rem.task") : Loc.T("cal.rem.event")).ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(col) };

        var info = new StackPanel { Spacing = 4, Children = { head, title, when } };
        if (item.Location != "") info.Children.Add(new TextBlock { Text = "📍 " + item.Location, FontSize = 13, Foreground = CalUi.Ink });
        if (item.Notes != "") info.Children.Add(new TextBlock { Text = item.Notes, FontSize = 12.5, Foreground = CalUi.Muted, TextWrapping = TextWrapping.Wrap, MaxHeight = 70 });

        var actions = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        Button Act(string text, Action a, bool primary = false)
        {
            var b = new Button
            {
                Content = text, Padding = new Thickness(12, 7), Margin = new Thickness(0, 0, 8, 8),
                Background = primary ? CalUi.Accent : CalUi.AccentSoft, Foreground = primary ? CalUi.White : CalUi.Ink,
            };
            b.Click += (_, _) => a();
            actions.Children.Add(b);
            return b;
        }
        var link = CalActions.NormalizeLink(item.Link);
        if (link != "" && CalActions.IsSafeLink(link)) Act("🔗 " + Loc.T("cal.rem.openlink"), () => CalActions.OpenLink(link), true);
        if (item.Document != "")
        {
            var exists = File.Exists(item.Document);
            var b = Act("📄 " + Loc.T("cal.rem.opendoc") + " · " + Path.GetFileName(item.Document), () => CalActions.OpenDocument(item.Document), link == "");
            b.IsEnabled = exists;
            if (!exists) ToolTip.SetTip(b, Loc.T("cal.err.doc"));
        }
        Act(Loc.T("cal.rem.opencal"), () => { OpenCalendar?.Invoke(); });

        var snooze = new ComboBox { MinWidth = 150 };
        foreach (var m in SnoozeOptions) snooze.Items.Add(new ComboBoxItem { Content = ItemEditorWindow.DurationText(m), Tag = m });
        snooze.SelectedIndex = Math.Max(0, Array.IndexOf(SnoozeOptions, s.SnoozeMinutes));
        var snoozeBtn = new Button { Content = Loc.T("cal.rem.snooze"), Padding = new Thickness(12, 7) };
        snoozeBtn.Click += (_, _) =>
        {
            var m = snooze.SelectedItem is ComboBoxItem { Tag: int v } ? v : s.SnoozeMinutes;
            ReminderService.Instance.Snooze(item, m); Close();
        };
        var dismiss = new Button { Content = Loc.T("cal.rem.dismiss"), Padding = new Thickness(16, 7), Background = CalUi.Accent, Foreground = CalUi.White };
        dismiss.Click += (_, _) => Close();
        var bottom = new Grid { ColumnDefinitions = new("Auto,Auto,*,Auto"), ColumnSpacing = 8 };
        bottom.Children.Add(snooze); Grid.SetColumn(snoozeBtn, 1); bottom.Children.Add(snoozeBtn); Grid.SetColumn(dismiss, 3); bottom.Children.Add(dismiss);

        var stripe = new Border { Width = 6, Background = new SolidColorBrush(col), CornerRadius = new CornerRadius(3) };
        var body = new StackPanel { Spacing = 12, Margin = new Thickness(18, 18, 20, 16), Children = { info, actions, bottom } };
        var grid = new Grid { ColumnDefinitions = new("Auto,*") };
        stripe.Margin = new Thickness(12, 16, 0, 16); grid.Children.Add(stripe); Grid.SetColumn(body, 1); grid.Children.Add(body);
        Content = grid;

        Opened += (_, _) =>
        {
            Open.Add(this);
            var wa = Screens.Primary?.WorkingArea;
            if (wa is { } a)
            {
                var scale = Screens.Primary!.Scaling;
                var idx = Open.Count - 1;
                Position = new PixelPoint(a.Right - (int)((Width + 16) * scale), Math.Max(a.Y, a.Bottom - (int)((Bounds.Height + 16) * scale) - idx * (int)((Bounds.Height + 12) * scale)));
            }
        };
        Closed += (_, _) => Open.Remove(this);
    }

    private static string WhenText(ReminderItem it, CalendarSettings s)
    {
        var c = CalUi.Culture;
        var day = it.When.Date == DateTime.Today ? Loc.T("cal.today") : it.When.Date == DateTime.Today.AddDays(1) ? Loc.T("cal.tomorrow") : it.When.ToString("dddd d MMMM", c);
        var t = it.AllDay ? Loc.T("cal.edit.allday") : CalUi.Time(it.When, s);
        var lead = it.MinutesBefore == 0 ? "" : " · " + ItemEditorWindow.ReminderText(it.MinutesBefore);
        return day + " · " + t + lead;
    }

    private static void Sound()
    {
        try
        {
            if (OperatingSystem.IsWindows()) MessageBeep(0x40);
            else if (OperatingSystem.IsMacOS()) Process.Start(new ProcessStartInfo("afplay", "/System/Library/Sounds/Glass.aiff") { UseShellExecute = false, CreateNoWindow = true });
            else Process.Start(new ProcessStartInfo("canberra-gtk-play", "-i bell") { UseShellExecute = false, CreateNoWindow = true });
        }
        catch { /* nessun audio disponibile */ }
    }

    private static void SystemNotify(ReminderItem item)
    {
        try
        {
            if (OperatingSystem.IsMacOS())
            {
                var t = item.Title.Replace("\\", "\\\\").Replace("\"", "\\\"");
                var psi = new ProcessStartInfo("osascript") { UseShellExecute = false, CreateNoWindow = true };
                psi.ArgumentList.Add("-e"); psi.ArgumentList.Add($"display notification \"{t}\" with title \"Stilo Office\"");
                Process.Start(psi);
            }
            else if (OperatingSystem.IsLinux())
            {
                var psi = new ProcessStartInfo("notify-send") { UseShellExecute = false, CreateNoWindow = true };
                psi.ArgumentList.Add("Stilo Office"); psi.ArgumentList.Add(item.Title);
                Process.Start(psi);
            }
        }
        catch { /* notify-send / osascript non disponibili */ }
    }

    [DllImport("user32.dll")] private static extern bool MessageBeep(uint type);
}
