using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Core.Calendar;

namespace Stilo.Office.App.Views.Calendar;

/// <summary>Impostazioni del calendario: vista, nuovi elementi, promemoria e posizione dei dati.</summary>
public sealed class CalendarSettingsWindow : Window
{
    private readonly CalendarSettings _s = CalendarSettings.Load();
    private readonly List<Action> _apply = [];
    private readonly StackPanel _page = new() { Spacing = 10, Margin = new Thickness(24, 16, 24, 16) };

    public CalendarSettingsWindow()
    {
        Title = Loc.T("cal.set.title"); Width = 560; Height = 720; MinWidth = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = CalUi.Panel;

        CalTheme.ApplyAccent(this);
        Section("cal.set.view");
        Combo("cal.set.firstday", [Loc.T("cal.set.auto"), .. Enumerable.Range(0, 7).Select(d => CalUi.Culture.DateTimeFormat.GetDayName((DayOfWeek)d))],
            _s.FirstDay + 1, i => _s.FirstDay = i - 1);
        Combo("cal.set.view.default", [Loc.T("cal.view.day"), Loc.T("cal.view.week"), Loc.T("cal.view.month")], _s.DefaultView, i => _s.DefaultView = i);
        Combo("cal.set.clock", [Loc.T("cal.set.clock.auto"), "24 h", "12 h (AM/PM)"], _s.ClockMode, i => _s.ClockMode = i);
        Number("cal.set.daystart", _s.DayStartHour, 0, 22, v => _s.DayStartHour = v);
        Number("cal.set.dayend", _s.DayEndHour, 1, 24, v => _s.DayEndHour = v);
        Combo("cal.set.slot", ["15 min", "30 min", "60 min"], _s.SlotMinutes switch { 15 => 0, 60 => 2, _ => 1 }, i => _s.SlotMinutes = new[] { 15, 30, 60 }[i]);
        Combo("cal.set.snap", ["5 min", "10 min", "15 min", "30 min"], _s.SnapMinutes switch { 5 => 0, 10 => 1, 30 => 3, _ => 2 }, i => _s.SnapMinutes = new[] { 5, 10, 15, 30 }[i]);
        Number("cal.set.hourheight", (int)_s.HourHeight, 32, 140, v => _s.HourHeight = v);
        Check("cal.set.weeknum", _s.ShowWeekNumbers, v => _s.ShowWeekNumbers = v);
        Check("cal.set.weekends", _s.ShowWeekends, v => _s.ShowWeekends = v);
        Check("cal.set.nowline", _s.ShowNowLine, v => _s.ShowNowLine = v);
        Check("cal.set.minimonth", _s.ShowMiniMonth, v => _s.ShowMiniMonth = v);
        Check("cal.set.showdone", _s.ShowCompletedTasks, v => _s.ShowCompletedTasks = v);

        Section("cal.set.new");
        Number("cal.set.duration", _s.DefaultDurationMinutes, 5, 1440, v => _s.DefaultDurationMinutes = v);
        Number("cal.set.taskhour", _s.DefaultTaskHour, 0, 23, v => _s.DefaultTaskHour = v);
        Color();
        Reminders();

        Section("cal.set.reminders");
        Check("cal.set.rem.on", _s.RemindersEnabled, v => _s.RemindersEnabled = v);
        Check("cal.set.rem.popup", _s.ReminderPopup, v => _s.ReminderPopup = v);
        Check("cal.set.rem.sound", _s.ReminderSound, v => _s.ReminderSound = v);
        Check("cal.set.rem.system", _s.ReminderSystemNotification, v => _s.ReminderSystemNotification = v);
        Number("cal.set.rem.snooze", _s.SnoozeMinutes, 1, 1440, v => _s.SnoozeMinutes = v);
        Number("cal.set.rem.catchup", _s.CatchUpHours, 0, 168, v => _s.CatchUpHours = v);

        Section("cal.set.data");
        _page.Children.Add(new TextBlock { Text = string.Format(Loc.T("cal.set.data.user"), CalendarPaths.UserName), Foreground = CalUi.Muted, FontSize = 12.5 });
        _page.Children.Add(new SelectableTextBlock { Text = CalendarPaths.Dir, Foreground = CalUi.Ink, FontSize = 12.5, TextWrapping = TextWrapping.Wrap });
        _page.Children.Add(new TextBlock { Text = Loc.T("cal.set.data.note"), Foreground = CalUi.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap });

        var cancel = new Button { Content = Loc.T("btn.cancel"), Padding = new Thickness(16, 8) };
        cancel.Click += (_, _) => Close();
        var save = new Button { Content = Loc.T("btn.save"), Padding = new Thickness(22, 8), Background = CalUi.Accent, Foreground = CalUi.White, FontWeight = FontWeight.SemiBold };
        save.Click += (_, _) => { foreach (var a in _apply) a(); CalendarSettings.Apply(_s); Close(); };
        var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(24, 12), Children = { cancel, save } };
        var bar = new Border { Child = footer, BorderBrush = CalUi.Border, BorderThickness = new Thickness(0, 1, 0, 0), Background = CalUi.Bg };
        DockPanel.SetDock(bar, Dock.Bottom);
        Content = new DockPanel { Children = { bar, new ScrollViewer { Content = _page } } };
    }

    private void Section(string key) => _page.Children.Add(new TextBlock
    {
        Text = Loc.T(key).ToUpperInvariant(), FontSize = 11, FontWeight = FontWeight.Bold, Foreground = CalUi.Accent, Margin = new Thickness(0, 14, 0, 2),
    });

    private Grid Row(string key, Control c)
    {
        var g = new Grid { ColumnDefinitions = new("*,Auto"), MinHeight = 34 };
        g.Children.Add(new TextBlock { Text = Loc.T(key), VerticalAlignment = VerticalAlignment.Center, Foreground = CalUi.Ink, FontSize = 13.5, TextWrapping = TextWrapping.Wrap });
        c.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(c, 1); g.Children.Add(c);
        _page.Children.Add(g);
        return g;
    }

    private void Check(string key, bool value, Action<bool> set)
    {
        var t = new ToggleSwitch { IsChecked = value, OnContent = "", OffContent = "" };
        Row(key, t); _apply.Add(() => set(t.IsChecked == true));
    }

    private void Combo(string key, string[] items, int index, Action<int> set)
    {
        var c = new ComboBox { MinWidth = 190, ItemsSource = items, SelectedIndex = Math.Clamp(index, 0, items.Length - 1) };
        Row(key, c); _apply.Add(() => set(Math.Max(0, c.SelectedIndex)));
    }

    private void Number(string key, int value, int min, int max, Action<int> set)
    {
        var n = new NumericUpDown { Minimum = min, Maximum = max, Value = value, Increment = 1, FormatString = "0", Width = 130 };
        Row(key, n); _apply.Add(() => set((int)(n.Value ?? value)));
    }

    private void Color()
    {
        var color = _s.DefaultColor;
        var wrap = new WrapPanel { MaxWidth = 280 };
        void Paint() { foreach (Button b in wrap.Children) b.BorderBrush = string.Equals((string?)b.Tag, color, StringComparison.OrdinalIgnoreCase) ? CalUi.Ink : Brushes.Transparent; }
        foreach (var hex in CalUi.Palette)
        {
            var b = new Button { Width = 24, Height = 24, Padding = new Thickness(0), Margin = new Thickness(3), CornerRadius = new CornerRadius(12), Background = CalUi.Br(hex), BorderThickness = new Thickness(2), Tag = hex };
            b.Click += (_, _) => { color = hex; Paint(); };
            wrap.Children.Add(b);
        }
        Paint(); Row("cal.set.color", wrap); _apply.Add(() => _s.DefaultColor = color);
    }

    private void Reminders()
    {
        var presets = new[] { 0, 5, 10, 15, 30, 60, 120, 1440 };
        var panel = new WrapPanel { MaxWidth = 300 };
        var boxes = new List<(int m, ToggleButton b)>();
        foreach (var m in presets)
        {
            var b = new ToggleButton { Content = m == 0 ? Loc.T("cal.rem.atstart") : ItemEditorWindow.DurationText(m), Margin = new Thickness(2), Padding = new Thickness(8, 4), IsChecked = _s.DefaultReminders.Contains(m) };
            boxes.Add((m, b)); panel.Children.Add(b);
        }
        Row("cal.set.defrem", panel);
        _apply.Add(() => _s.DefaultReminders = boxes.Where(x => x.b.IsChecked == true).Select(x => x.m).ToList());
    }
}
