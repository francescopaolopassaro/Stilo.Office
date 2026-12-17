using Avalonia;
using Avalonia.VisualTree;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Stilo.Office.Core;
using Stilo.Office.Core.Calendar;

namespace Stilo.Office.App.Views.Calendar;

/// <summary>Modulo Calendario nativo: attività a sinistra, calendario (giorno / settimana / mese) a destra.</summary>
public sealed class CalendarView : UserControl
{
    private readonly CalendarStore _store = CalendarStore.Instance;
    private CalendarSettings _s = CalendarSettings.Current;

    private DateTime _anchor = DateTime.Today;
    private int _view;
    private int _filter;
    private bool _syncing;

    private readonly TextBlock _title = new();
    private readonly ToggleButton[] _viewButtons = new ToggleButton[3];
    private readonly ToggleButton[] _filterButtons = new ToggleButton[4];
    private readonly TimeGridControl _grid = new();
    private readonly DayHeaderControl _header = new();
    private readonly MonthGridControl _month = new();
    private readonly ScrollViewer _gridScroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private readonly Grid _timeHost = new();
    private readonly StackPanel _taskList = new() { Spacing = 2 };
    private readonly TextBox _quickAdd = new();
    private readonly MiniMonthControl _mini = new();
    private readonly ColumnDefinition _leftCol = new();
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(30) };
    private readonly Border _miniHost = new();
    private readonly TextBlock _taskCount = new();
    private DateTime _lastDay = DateTime.Today;
    private bool _didScroll;

    public CalendarView()
    {
        Focusable = true; CalTheme.ApplyAccent(this);
        _view = _s.DefaultView;
        Content = Build();
        WireGrid();
        _store.Changed += OnStoreChanged;
        CalendarSettings.Saved += OnSettingsSaved;
        _clock.Tick += (_, _) =>
        {
            if (_lastDay != DateTime.Today) { _lastDay = DateTime.Today; Refresh(); }
            else { _grid.InvalidateVisual(); _header.InvalidateVisual(); }
        };
        ApplySettings();
        Refresh();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _clock.Start();
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _clock.Stop();
    }

    private void OnStoreChanged() => Dispatcher.UIThread.Post(Refresh);
    private void OnSettingsSaved() => Dispatcher.UIThread.Post(() => { _s = CalendarSettings.Current; ApplySettings(); Refresh(); });

    private Window? Owner => TopLevel.GetTopLevel(this) as Window;

    // ── Struttura ────────────────────────────────────────────────────────────────────────

    private Control Build()
    {
        var root = new Grid { ColumnDefinitions = { _leftCol, new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, Background = CalUi.Bg };
        var left = BuildTasks();
        var splitter = new GridSplitter { Width = 5, Background = Brushes.Transparent, ResizeDirection = GridResizeDirection.Columns };
        splitter.DragCompleted += (_, _) => { _s.TaskPanelWidth = _leftCol.ActualWidth; _s.Save(); };
        Grid.SetColumn(splitter, 1);
        var right = BuildCalendar();
        Grid.SetColumn(right, 2);
        root.Children.Add(left); root.Children.Add(splitter); root.Children.Add(right);
        return root;
    }

    private static Button Flat(string text, string? tip = null, double padX = 12)
    {
        var b = new Button { Content = text, Padding = new Thickness(padX, 7), Background = Brushes.Transparent, BorderBrush = CalUi.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Foreground = CalUi.Ink };
        if (tip is not null) ToolTip.SetTip(b, tip);
        return b;
    }

    private static ToggleButton Pill(string text)
    {
        var b = new ToggleButton { Content = text, Padding = new Thickness(13, 6), CornerRadius = new CornerRadius(14), FontSize = 12.5, Background = Brushes.Transparent, BorderThickness = new Thickness(1), BorderBrush = CalUi.Border, Margin = new Thickness(0, 0, 6, 6) };
        return b;
    }

    private void StylePill(ToggleButton b)
    {
        var on = b.IsChecked == true;
        b.Background = on ? CalUi.Accent : Brushes.Transparent; b.Foreground = on ? CalUi.White : CalUi.Ink; b.BorderBrush = on ? CalUi.Accent : CalUi.Border;
        b.Resources["ToggleButtonBackgroundChecked"] = CalUi.Accent; b.Resources["ToggleButtonBackgroundCheckedPointerOver"] = CalUi.Accent;
        b.Resources["ToggleButtonForegroundChecked"] = CalUi.White; b.Resources["ToggleButtonForegroundCheckedPointerOver"] = CalUi.White;
        b.Resources["ToggleButtonBackgroundCheckedPressed"] = CalUi.Accent; b.Resources["ToggleButtonForegroundCheckedPressed"] = CalUi.White;
    }

    // Pannello attività (sinistra)
    private Control BuildTasks()
    {
        _title.FontSize = 22; _title.FontWeight = FontWeight.SemiBold; _title.Foreground = CalUi.Ink;

        var head = new Grid { ColumnDefinitions = new("*,Auto"), Margin = new Thickness(20, 20, 16, 6) };
        head.Children.Add(new StackPanel
        {
            Children =
            {
                new TextBlock { Text = Loc.T("cal.tasks"), FontSize = 22, FontWeight = FontWeight.SemiBold, Foreground = CalUi.Ink },
                _taskCount,
            },
        });
        _taskCount.FontSize = 12.5; _taskCount.Foreground = CalUi.Muted;
        var addTask = new Button { Content = "+", FontSize = 20, Width = 38, Height = 38, Padding = new Thickness(0, -3, 0, 0), CornerRadius = new CornerRadius(19), Background = CalUi.Accent, Foreground = CalUi.White, HorizontalContentAlignment = HorizontalAlignment.Center };
        ToolTip.SetTip(addTask, Loc.T("cal.task.new"));
        addTask.Click += (_, _) => NewTask(null);
        Grid.SetColumn(addTask, 1); head.Children.Add(addTask);

        _quickAdd.PlaceholderText = Loc.T("cal.task.quick"); _quickAdd.Margin = new Thickness(16, 6, 16, 8); _quickAdd.Padding = new Thickness(12, 9); _quickAdd.CornerRadius = new CornerRadius(10);
        _quickAdd.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            var t = (_quickAdd.Text ?? "").Trim(); if (t == "") return;
            var task = new CalendarTask { Title = t, Color = _s.DefaultColor, Due = _filter == 1 ? DateTime.Today : null };
            _store.Save(task); _quickAdd.Text = ""; e.Handled = true;
        };

        _mini.Margin = new Thickness(14, 0, 14, 6);
        _mini.DateChosen = d => { if (_syncing) return; _anchor = d.Date; Refresh(); };
        _mini.BusyDays = (from, to) => { var set = new HashSet<DateTime>(); foreach (var o in _store.Query(from, to)) for (var x = o.Start.Date; x <= o.End.Date && x < to; x = x.AddDays(1)) set.Add(x); foreach (var t in _store.Tasks()) if (t.Due is { } due && !t.Done && due >= from && due < to) set.Add(due.Date); return set; };
        _miniHost.Child = _mini; _miniHost.BorderBrush = CalUi.Border; _miniHost.BorderThickness = new Thickness(0, 0, 0, 1);

        var filters = new WrapPanel { Margin = new Thickness(16, 6, 12, 2) };
        var names = new[] { "cal.f.open", "cal.f.today", "cal.f.week", "cal.f.done" };
        for (var i = 0; i < 4; i++)
        {
            var idx = i; var b = Pill(Loc.T(names[i]));
            b.IsChecked = i == _filter;
            b.Click += (_, _) => { _filter = idx; for (var k = 0; k < 4; k++) { _filterButtons[k].IsChecked = k == idx; StylePill(_filterButtons[k]); } RebuildTasks(); };
            _filterButtons[i] = b; StylePill(b); filters.Children.Add(b);
        }

        var list = new ScrollViewer { Content = new Border { Child = _taskList, Padding = new Thickness(8, 0, 8, 16) }, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var top = new StackPanel { Children = { head, _quickAdd, _miniHost, filters } };
        var dock = new DockPanel { Background = CalUi.Panel };
        DockPanel.SetDock(top, Dock.Top);
        dock.Children.Add(top); dock.Children.Add(list);
        return new Border { Child = dock, Background = CalUi.Panel, BorderBrush = CalUi.Border, BorderThickness = new Thickness(0, 0, 1, 0), MinWidth = 260 };
    }

    // Calendario (destra)
    private Control BuildCalendar()
    {
        var today = Flat(Loc.T("cal.today"), null, 16);
        today.Click += (_, _) => { _anchor = DateTime.Today; _didScroll = false; Refresh(); };
        var prev = Flat("‹", Loc.T("cal.prev"), 12); prev.FontSize = 18; prev.Padding = new Thickness(12, 3);
        var next = Flat("›", Loc.T("cal.next"), 12); next.FontSize = 18; next.Padding = new Thickness(12, 3);
        prev.Click += (_, _) => Step(-1); next.Click += (_, _) => Step(1);
        _title.VerticalAlignment = VerticalAlignment.Center; _title.Margin = new Thickness(14, 0, 0, 0);

        var seg = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 12, 0) };
        var vn = new[] { "cal.view.day", "cal.view.week", "cal.view.month" };
        for (var i = 0; i < 3; i++)
        {
            var idx = i; var b = Pill(Loc.T(vn[i])); b.Margin = new Thickness(0, 0, 4, 0); b.IsChecked = i == _view;
            b.Click += (_, _) => { _view = idx; _didScroll = false; for (var k = 0; k < 3; k++) { _viewButtons[k].IsChecked = k == idx; StylePill(_viewButtons[k]); } Refresh(); };
            _viewButtons[i] = b; StylePill(b); seg.Children.Add(b);
        }

        var newEvent = new Button { Content = "+  " + Loc.T("cal.event.new"), Padding = new Thickness(16, 8), CornerRadius = new CornerRadius(10), Background = CalUi.Accent, Foreground = CalUi.White, FontWeight = FontWeight.SemiBold };
        newEvent.Click += (_, _) => NewEvent(NextSlot(), null);

        var more = Flat("⋯", Loc.T("cal.more.tip"), 12); more.FontSize = 18; more.Padding = new Thickness(12, 2);
        var menu = new MenuFlyout();
        MenuItem Mi(string key, Action a) { var m = new MenuItem { Header = Loc.T(key) }; m.Click += (_, _) => a(); return m; }
        menu.Items.Add(Mi("cal.menu.import", () => _ = ImportAsync()));
        menu.Items.Add(Mi("cal.menu.exportjson", () => _ = ExportAsync(false)));
        menu.Items.Add(Mi("cal.menu.exportics", () => _ = ExportAsync(true)));
        menu.Items.Add(new Separator());
        menu.Items.Add(Mi("cal.menu.settings", () => _ = new CalendarSettingsWindow().ShowDialog(Owner!)));
        more.Flyout = menu;

        var bar = new Grid { ColumnDefinitions = new("Auto,Auto,Auto,*,Auto,Auto,Auto"), Margin = new Thickness(20, 16, 20, 12) };
        bar.Children.Add(today); Grid.SetColumn(prev, 1); bar.Children.Add(prev);
        var nextWrap = new StackPanel { Orientation = Orientation.Horizontal, Children = { next, _title } }; Grid.SetColumn(nextWrap, 2); Grid.SetColumnSpan(nextWrap, 2); bar.Children.Add(nextWrap);
        prev.Margin = new Thickness(8, 0, 4, 0);
        Grid.SetColumn(seg, 4); bar.Children.Add(seg);
        newEvent.Margin = new Thickness(0, 0, 8, 0); Grid.SetColumn(newEvent, 5); bar.Children.Add(newEvent);
        Grid.SetColumn(more, 6); bar.Children.Add(more);

        _gridScroll.Content = _grid;
        _timeHost.RowDefinitions = new("Auto,*");
        _timeHost.Children.Add(_header);
        Grid.SetRow(_gridScroll, 1); _timeHost.Children.Add(_gridScroll);

        var host = new Grid { Margin = new Thickness(20, 0, 20, 20) };
        var card = new Border { Background = CalUi.Panel, BorderBrush = CalUi.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), ClipToBounds = true, BoxShadow = BoxShadows.Parse("0 6 24 0 #14000000") };
        var inner = new Grid { Children = { _timeHost, _month } };
        card.Child = inner; host.Children.Add(card);

        var dock = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        dock.Children.Add(bar); dock.Children.Add(host);
        return dock;
    }

    private void WireGrid()
    {
        _grid.ItemActivated = OpenItem; _header.ItemActivated = OpenItem; _month.ItemActivated = OpenItem;
        _grid.CreateRequested = (s, e) => NewEvent(s, e);
        _header.CreateAllDay = d => NewEvent(d, d, true);
        _header.DayClicked = d => { _anchor = d; _view = 0; SyncViewButtons(); Refresh(); };
        _month.DayClicked = d => { _syncing = true; _anchor = d; _mini.Update(d, _s); _syncing = false; };
        _month.CreateRequested = d => NewEvent(d.AddHours(_s.DayStartHour > 8 ? _s.DayStartHour : 9), null);
        _month.DayOpened = d => { _anchor = d; _view = 0; SyncViewButtons(); Refresh(); };
        _grid.ItemMoved = Move; _month.ItemMoved = Move;
        _grid.TaskDropped = ScheduleTask; _header.TaskDropped = ScheduleTask; _month.TaskDropped = ScheduleTask;
    }

    private void SyncViewButtons() { for (var k = 0; k < 3; k++) { _viewButtons[k].IsChecked = k == _view; StylePill(_viewButtons[k]); } }

    private void ApplySettings()
    {
        _leftCol.Width = new GridLength(_s.TaskPanelWidth); _leftCol.MinWidth = 260; _leftCol.MaxWidth = 560;
        _miniHost.IsVisible = _s.ShowMiniMonth;
    }

    // ── Navigazione e dati ───────────────────────────────────────────────────────────────

    private void Step(int dir)
    {
        _anchor = _view switch { 0 => _anchor.AddDays(dir), 1 => _anchor.AddDays(7 * dir), _ => _anchor.AddMonths(dir) };
        Refresh();
    }

    private List<DateTime> VisibleDays()
    {
        if (_view == 0) return [_anchor.Date];
        var start = CalUi.StartOfWeek(_anchor, _s.EffectiveFirstDay);
        return Enumerable.Range(0, 7).Select(i => start.AddDays(i)).Where(d => _s.ShowWeekends || d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).ToList();
    }

    private List<CalItem> ItemsBetween(DateTime from, DateTime to)
    {
        var list = _store.Query(from, to).Select(CalUi.FromOccurrence).ToList();
        foreach (var t in _store.Tasks())
        {
            if (t.Due is not { } due || due < from || due >= to) continue;
            if (t.Done && !_s.ShowCompletedTasks) continue;
            list.Add(CalUi.FromTask(t));
        }
        return list;
    }

    private void Refresh()
    {
        var c = CalUi.Culture;
        _grid.SelectedId = null;
        if (_view == 2)
        {
            var first = new DateTime(_anchor.Year, _anchor.Month, 1);
            var from = CalUi.StartOfWeek(first, _s.EffectiveFirstDay); var to = CalUi.StartOfWeek(first.AddMonths(1).AddDays(-1), _s.EffectiveFirstDay).AddDays(7);
            _month.SelectedDay = _anchor.Date;
            _month.Update(first, ItemsBetween(from, to), _s);
            _title.Text = Cap(first.ToString("MMMM yyyy", c));
        }
        else
        {
            var days = VisibleDays();
            var items = ItemsBetween(days[0], days[^1].AddDays(1));
            _header.Update(days, items, _s);
            _grid.Update(days, items, _s);
            _title.Text = _view == 0 ? Cap(days[0].ToString("dddd d MMMM yyyy", c)) : RangeTitle(days[0], days[^1], c);
            if (!_didScroll && IsEffectivelyVisible && days.Any(d => d == DateTime.Today || _view == 0 || true)) ScrollToNow();
        }
        _timeHost.IsVisible = _view != 2; _month.IsVisible = _view == 2;
        _syncing = true; _mini.Update(_anchor, _s); _syncing = false;
        RebuildTasks();
    }

    private void ScrollToNow()
    {
        _didScroll = true;
        Dispatcher.UIThread.Post(() =>
        {
            var focus = DateTime.Now.Date == _anchor.Date || (_view == 1 && VisibleDays().Contains(DateTime.Today))
                ? Math.Max(0, _grid.YOf(DateTime.Now) - _gridScroll.Viewport.Height / 3)
                : Math.Max(0, _s.DayStartHour * _s.HourHeight - 12);
            _gridScroll.Offset = new Vector(0, focus);
        }, DispatcherPriority.Loaded);
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    private static string RangeTitle(DateTime a, DateTime b, System.Globalization.CultureInfo c) =>
        a.Month == b.Month ? $"{a.Day} – {b.Day} {Cap(b.ToString("MMMM yyyy", c))}"
        : a.Year == b.Year ? $"{a.ToString("d MMM", c)} – {b.ToString("d MMM yyyy", c)}"
        : $"{a.ToString("d MMM yyyy", c)} – {b.ToString("d MMM yyyy", c)}";

    private DateTime NextSlot()
    {
        var day = _anchor.Date == DateTime.Today || _view != 0 && VisibleDays().Contains(DateTime.Today) ? DateTime.Now : _anchor.Date.AddHours(Math.Max(8, _s.DayStartHour));
        var m = (int)Math.Ceiling(day.Minute / 30.0) * 30;
        return new DateTime(day.Year, day.Month, day.Day, day.Hour, 0, 0).AddMinutes(m);
    }

    // ── Eventi e attività ────────────────────────────────────────────────────────────────

    private async void NewEvent(DateTime start, DateTime? end, bool allDay = false)
    {
        if (Owner is not { } o) return;
        var e = new CalendarEntry
        {
            Start = start, End = end is { } en && !allDay ? en : allDay ? start.Date : start.AddMinutes(_s.DefaultDurationMinutes),
            AllDay = allDay, Color = _s.DefaultColor, Reminders = _s.DefaultReminders.ToList(),
        };
        if (allDay) e.Start = start.Date;
        await ItemEditorWindow.ShowEventAsync(o, e, true, _s);
    }

    private async void NewTask(DateTime? due)
    {
        if (Owner is not { } o) return;
        var t = new CalendarTask { Color = _s.DefaultColor, Due = due, Reminders = [] };
        await ItemEditorWindow.ShowTaskAsync(o, t, true, _s);
    }

    private async void OpenItem(CalItem it)
    {
        if (Owner is not { } o) return;
        if (it.IsTask) { if (_store.FindTask(it.Id) is { } t) await ItemEditorWindow.ShowTaskAsync(o, t, false, _s); }
        else if (_store.FindEvent(it.Id) is { } e) await ItemEditorWindow.ShowEventAsync(o, e, false, _s, it.Start);
    }

    /// <summary>Un'attività trascinata dall'elenco sul calendario: prende quella data (e quell'ora se rilasciata sulla griglia).</summary>
    private void ScheduleTask(Guid id, DateTime when, bool timed)
    {
        CalDrag.TaskId = null;
        if (_store.FindTask(id) is not { } t) return;
        t.Due = timed ? when : when.Date; t.HasTime = timed;
        if (t.Done) { t.Done = false; t.DoneAt = null; }
        _store.Save(t);
    }

    private void Move(CalItem it, DateTime newStart, DateTime newEnd)
    {
        if (it.IsTask)
        {
            if (_store.FindTask(it.Id) is not { } t) return;
            t.Due = t.HasTime ? newStart : newStart.Date;
            _store.Save(t);
            return;
        }
        if (_store.FindEvent(it.Id) is not { } e) return;
        var ds = newStart - it.Start; var de = newEnd - it.End;
        e.Start += ds; e.End += de;
        if (e.IsRecurring) e.Exceptions = e.Exceptions.Select(x => x + ds).ToList();
        _store.Save(e);
    }

    // ── Elenco attività ──────────────────────────────────────────────────────────────────

    private void RebuildTasks()
    {
        _taskList.Children.Clear();
        var all = _store.Tasks();
        var open = all.Count(t => !t.Done);
        _taskCount.Text = string.Format(Loc.T("cal.tasks.count"), open, all.Count - open);
        var today = DateTime.Today;
        IEnumerable<CalendarTask> list = _filter switch
        {
            1 => all.Where(t => !t.Done && t.Due is { } d && d.Date <= today),
            2 => all.Where(t => !t.Done && t.Due is { } d && d.Date >= today && d.Date <= today.AddDays(7)),
            3 => all.Where(t => t.Done),
            _ => all.Where(t => !t.Done),
        };
        var groups = list.OrderBy(t => t.Due ?? DateTime.MaxValue).ThenByDescending(t => t.Priority).ThenBy(t => t.Title)
            .GroupBy(t => t.Due is { } d ? (_filter == 3 ? d.Date : d.Date < today ? DateTime.MinValue : d.Date) : DateTime.MaxValue).ToList();
        if (groups.Count == 0)
        {
            _taskList.Children.Add(new TextBlock { Text = Loc.T(_filter == 3 ? "cal.tasks.nodone" : "cal.tasks.empty"), Foreground = CalUi.Faint, Margin = new Thickness(14, 24), TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center });
            return;
        }
        foreach (var g in groups)
        {
            var label = g.Key == DateTime.MinValue ? Loc.T("cal.overdue") : g.Key == DateTime.MaxValue ? Loc.T("cal.nodate")
                : g.Key == today ? Loc.T("cal.today") : g.Key == today.AddDays(1) ? Loc.T("cal.tomorrow") : Cap(g.Key.ToString("dddd d MMMM", CalUi.Culture));
            _taskList.Children.Add(new TextBlock
            {
                Text = label.ToUpper(CalUi.Culture), FontSize = 11, FontWeight = FontWeight.Bold, Margin = new Thickness(12, 14, 8, 4),
                Foreground = g.Key == DateTime.MinValue ? CalUi.Now : CalUi.Accent,
            });
            foreach (var t in g) _taskList.Children.Add(TaskRow(t));
        }
    }

    private Control TaskRow(CalendarTask t)
    {
        var col = CalUi.ColorOf(t.Color, _s.DefaultColor);
        var circle = new Button
        {
            Width = 24, Height = 24, Padding = new Thickness(0), CornerRadius = new CornerRadius(12), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 10, 0),
            BorderBrush = new SolidColorBrush(col), BorderThickness = new Thickness(2), Background = t.Done ? new SolidColorBrush(col) : Brushes.Transparent,
            Content = t.Done ? new TextBlock { Text = "✓", Foreground = CalUi.White, FontSize = 13, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -2, 0, 0) } : null,
        };
        ToolTip.SetTip(circle, Loc.T(t.Done ? "cal.task.reopen" : "cal.task.complete"));
        circle.Click += (_, e) => { t.Done = !t.Done; t.DoneAt = t.Done ? DateTime.Now : null; _store.Save(t); e.Handled = true; };

        var title = new TextBlock
        {
            Text = t.Title, FontSize = 14, FontWeight = FontWeight.Medium, TextWrapping = TextWrapping.Wrap,
            Foreground = t.Done ? CalUi.Muted : CalUi.Ink, TextDecorations = t.Done ? TextDecorations.Strikethrough : null,
        };
        var sub = new List<string>();
        if (t.Due is { } d)
        {
            var late = !t.Done && (t.HasTime ? d < DateTime.Now : d.Date < DateTime.Today);
            var text = (d.Date == DateTime.Today ? Loc.T("cal.today") : d.Date == DateTime.Today.AddDays(1) ? Loc.T("cal.tomorrow") : d.ToString("d MMM", CalUi.Culture)) + (t.HasTime ? " · " + CalUi.Time(d, _s) : "");
            sub.Add(text);
            if (late) title.Foreground = CalUi.Now;
        }
        if (t.Reminders.Count > 0) sub.Add("🔔");
        if (t.Link != "") sub.Add("🔗");
        if (t.Document != "") sub.Add("📄");
        if (t.Notes != "") sub.Add("≡");

        var text2 = new StackPanel { Spacing = 1, Children = { title } };
        if (sub.Count > 0) text2.Children.Add(new TextBlock { Text = string.Join("  ", sub), FontSize = 11.5, Foreground = CalUi.Muted });

        var prio = new Border { Width = 4, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 2, 8, 2), Background = t.Priority switch { 3 => CalUi.Br("#D9534F"), 2 => CalUi.Br("#E8833A"), 1 => CalUi.Br("#5BA36B"), _ => Brushes.Transparent } };

        var row = new Grid { ColumnDefinitions = new("Auto,Auto,*") };
        row.Children.Add(prio); Grid.SetColumn(circle, 1); row.Children.Add(circle); Grid.SetColumn(text2, 2); row.Children.Add(text2);
        var card = new Border { Child = row, Padding = new Thickness(8, 8, 10, 8), CornerRadius = new CornerRadius(10), Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand) };
        card.PointerEntered += (_, _) => card.Background = CalUi.Bg;
        card.PointerExited += (_, _) => card.Background = Brushes.Transparent;
        Point? pressAt = null; var dragging = false; PointerPressedEventArgs? pressedArgs = null;
        card.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(card).Properties.IsLeftButtonPressed || e.Source is Visual v && v.FindAncestorOfType<Button>() is not null) return;
            pressAt = e.GetPosition(card); dragging = false; pressedArgs = e;
        };
        card.PointerMoved += async (_, e) =>
        {
            if (pressAt is not { } a || dragging || !e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) return;
            var p = e.GetPosition(card);
            if ((p - a).X * (p - a).X + (p - a).Y * (p - a).Y < 49) return;
            dragging = true;
            CalDrag.TaskId = t.Id; CalDrag.Title = t.Title; CalDrag.Color = t.Color;
            var item = new DataTransferItem(); item.Set(DataFormat.Text, t.Id.ToString());
            var dt = new DataTransfer(); dt.Add(item);
            try { await DragDrop.DoDragDropAsync(pressedArgs!, dt, DragDropEffects.Move); }
            finally { CalDrag.TaskId = null; pressAt = null; }
        };
        card.PointerReleased += async (_, e) =>
        {
            var open = pressAt is not null && !dragging; pressAt = null;
            if (open && Owner is { } o) await ItemEditorWindow.ShowTaskAsync(o, t, false, _s);
        };
        return card;
    }

    // ── Importa / esporta ────────────────────────────────────────────────────────────────

    private async Task ExportAsync(bool ics)
    {
        if (Owner is not { } o) return;
        var file = await o.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Loc.T("cal.menu.export"), SuggestedFileName = "calendario-" + DateTime.Today.ToString("yyyy-MM-dd") + (ics ? ".ics" : ".json"),
            DefaultExtension = ics ? "ics" : "json",
            FileTypeChoices = [new FilePickerFileType(ics ? "iCalendar" : "JSON") { Patterns = [ics ? "*.ics" : "*.json"] }],
        });
        if (file?.TryGetLocalPath() is not { } path) return;
        try
        {
            await Task.Run(() => _store.Export(path));
            var (e, t) = _store.Counts();
            await CalActions.ChooseAsync(o, Loc.T("cal.menu.export"), string.Format(Loc.T("cal.export.done"), e, t, path), Loc.T("btn.close"));
        }
        catch (Exception ex) { await CalActions.ChooseAsync(o, Loc.T("cal.menu.export"), ex.Message, Loc.T("btn.close")); }
    }

    private async Task ImportAsync()
    {
        if (Owner is not { } o) return;
        var files = await o.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T("cal.menu.import"), AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(Loc.T("cal.import.types")) { Patterns = ["*.ics", "*.json"] }],
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path) return;
        try
        {
            var (e, t) = await Task.Run(() => _store.Import(path));
            await CalActions.ChooseAsync(o, Loc.T("cal.menu.import"), string.Format(Loc.T("cal.import.done"), e, t), Loc.T("btn.close"));
        }
        catch (Exception ex) { await CalActions.ChooseAsync(o, Loc.T("cal.menu.import"), Loc.T("cal.import.err") + "\n" + ex.Message, Loc.T("btn.close")); }
    }

    // ── Tastiera ─────────────────────────────────────────────────────────────────────────

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Source is TextBox || e.KeyModifiers != KeyModifiers.None && e.KeyModifiers != KeyModifiers.Control) return;
        switch (e.Key)
        {
            case Key.Left: Step(-1); e.Handled = true; break;
            case Key.Right: Step(1); e.Handled = true; break;
            case Key.T: _anchor = DateTime.Today; _didScroll = false; Refresh(); e.Handled = true; break;
            case Key.D: _view = 0; SyncViewButtons(); Refresh(); e.Handled = true; break;
            case Key.W: _view = 1; SyncViewButtons(); Refresh(); e.Handled = true; break;
            case Key.M: _view = 2; SyncViewButtons(); Refresh(); e.Handled = true; break;
            case Key.N when e.KeyModifiers == KeyModifiers.Control: NewEvent(NextSlot(), null); e.Handled = true; break;
        }
    }
}
