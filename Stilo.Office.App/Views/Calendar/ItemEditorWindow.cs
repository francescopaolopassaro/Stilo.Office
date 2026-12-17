using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Stilo.Office.Core;
using Stilo.Office.Core.Calendar;

namespace Stilo.Office.App.Views.Calendar;

/// <summary>Finestra per creare o modificare un evento o un'attività: orari, ripetizione, colore, promemoria, link e documento.</summary>
public sealed class ItemEditorWindow : Window
{
    private static readonly int[] Presets = [0, 5, 10, 15, 30, 60, 120, 1440, 2880, 10080];

    private readonly CalendarStore _store = CalendarStore.Instance;
    private readonly CalendarSettings _s;
    private readonly CalendarEntry? _event;
    private readonly CalendarTask? _task;
    private readonly bool _isNew;
    private bool _asTask;
    private string _color;
    private readonly List<int> _reminders = [];

    private readonly TextBox _title = new(), _location = new(), _notes = new(), _link = new(), _doc = new();
    private readonly CheckBox _allDay = new(), _noDue = new(), _repeatUntil = new();
    private readonly CalendarDatePicker _startD = new(), _endD = new(), _untilD = new();
    private readonly TimePicker _startT = new(), _endT = new();
    private readonly ComboBox _repeat = new(), _priority = new(), _preset = new();
    private readonly NumericUpDown _interval = new();
    private readonly WrapPanel _chips = new(), _swatches = new(), _weekdays = new();
    private readonly List<ToggleButton> _dayToggles = [];
    private readonly RadioButton _kindEvent = new(), _kindTask = new();
    private readonly StackPanel _eventOnly = new(), _taskOnly = new(), _repeatBox = new(), _endBox = new();
    private DateTime? _occ;
    private readonly TextBlock _everyLbl = new();
    private readonly TextBlock _error = new();
    private readonly Button _delete = new();

    private ItemEditorWindow(CalendarEntry? ev, CalendarTask? task, bool isNew, CalendarSettings s)
    {
        _event = ev; _task = task; _isNew = isNew; _s = s; _asTask = task is not null;
        _color = (ev?.Color is { Length: > 0 } c ? c : task?.Color is { Length: > 0 } c2 ? c2 : s.DefaultColor);
        Title = Loc.T(isNew ? "cal.edit.new" : _asTask ? "cal.edit.task" : "cal.edit.event");
        Width = 560; Height = 760; MinWidth = 480; MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = CalUi.Panel;
        CalTheme.ApplyAccent(this);
        Build();
        Load();
    }

    public static async Task<bool> ShowEventAsync(Window owner, CalendarEntry ev, bool isNew, CalendarSettings s, DateTime? occurrenceStart = null)
    {
        var w = new ItemEditorWindow(ev, null, isNew, s) { _occ = occurrenceStart };
        await w.ShowDialog(owner);
        return w._saved;
    }

    public static async Task<bool> ShowTaskAsync(Window owner, CalendarTask t, bool isNew, CalendarSettings s)
    {
        var w = new ItemEditorWindow(null, t, isNew, s);
        await w.ShowDialog(owner);
        return w._saved;
    }

    private bool _saved;

    // ── Costruzione ──────────────────────────────────────────────────────────────────────

    private static TextBlock Lbl(string key) => new() { Text = Loc.T(key), FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = CalUi.Muted, Margin = new Thickness(0, 0, 0, 4) };

    private static StackPanel Field(string key, Control c) => new() { Spacing = 0, Children = { Lbl(key), c } };

    private void Build()
    {
        _title.PlaceholderText = Loc.T("cal.edit.title.ph"); _title.FontSize = 20; _title.FontWeight = FontWeight.SemiBold; _title.Padding = new Thickness(10, 8);
        _location.PlaceholderText = Loc.T("cal.edit.location.ph");
        _link.PlaceholderText = "https://…"; _doc.PlaceholderText = Loc.T("cal.edit.doc.ph");
        _notes.AcceptsReturn = true; _notes.TextWrapping = TextWrapping.Wrap; _notes.MinHeight = 80; _notes.PlaceholderText = Loc.T("cal.edit.notes.ph");

        _kindEvent.Content = Loc.T("cal.kind.event"); _kindTask.Content = Loc.T("cal.kind.task");
        _kindEvent.GroupName = _kindTask.GroupName = "kind";
        _kindEvent.IsChecked = !_asTask; _kindTask.IsChecked = _asTask;
        _kindEvent.IsCheckedChanged += (_, _) => { if (_kindEvent.IsChecked == true) { _asTask = false; ApplyKind(); } };
        _kindTask.IsCheckedChanged += (_, _) => { if (_kindTask.IsChecked == true) { _asTask = true; ApplyKind(); } };

        _allDay.Content = Loc.T("cal.edit.allday");
        _allDay.IsCheckedChanged += (_, _) => ApplyKind();
        _noDue.Content = Loc.T("cal.edit.nodue");
        _noDue.IsCheckedChanged += (_, _) => ApplyKind();

        foreach (var d in new[] { _startD, _endD, _untilD }) { d.Width = 150; d.IsTodayHighlighted = true; }
        foreach (var t in new[] { _startT, _endT }) { t.ClockIdentifier = _s.Use24Hours ? "24HourClock" : "12HourClock"; t.MinuteIncrement = 5; }

        _startD.SelectedDateChanged += (_, _) => KeepEndAfterStart();
        _startT.SelectedTimeChanged += (_, _) => KeepEndAfterStart();

        var when = new Grid { ColumnDefinitions = new("Auto,*"), RowDefinitions = new("Auto,Auto"), ColumnSpacing = 10, RowSpacing = 8 };
        var startLbl = Lbl("cal.edit.start"); var endLbl = Lbl("cal.edit.end");
        var startRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _startD, _startT } };
        var endRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _endD, _endT } };
        when.Children.Add(new StackPanel { Children = { startLbl, startRow } });
        _endBox.Children.Add(endLbl); _endBox.Children.Add(endRow); var endBox = _endBox;
        Grid.SetRow(endBox, 1); when.Children.Add(endBox);

        // Ripetizione
        foreach (var (k, key) in new[] { (RepeatKind.None, "cal.rep.none"), (RepeatKind.Daily, "cal.rep.daily"), (RepeatKind.Weekly, "cal.rep.weekly"), (RepeatKind.Monthly, "cal.rep.monthly"), (RepeatKind.Yearly, "cal.rep.yearly") })
            _repeat.Items.Add(new ComboBoxItem { Content = Loc.T(key), Tag = k });
        _repeat.SelectedIndex = 0; _repeat.MinWidth = 180;
        _repeat.SelectionChanged += (_, _) => ApplyKind();
        _interval.Minimum = 1; _interval.Maximum = 365; _interval.Value = 1; _interval.Width = 125; _interval.FormatString = "0";
        var first = _s.EffectiveFirstDay;
        for (var i = 0; i < 7; i++)
        {
            var dow = (DayOfWeek)(((int)first + i) % 7);
            var tb = new ToggleButton { Content = CalUi.Culture.DateTimeFormat.GetAbbreviatedDayName(dow).TrimEnd('.'), Tag = dow, Padding = new Thickness(8, 4), Margin = new Thickness(0, 0, 4, 4) };
            _dayToggles.Add(tb); _weekdays.Children.Add(tb);
        }
        _repeatUntil.Content = Loc.T("cal.rep.until");
        _repeatUntil.IsCheckedChanged += (_, _) => _untilD.IsEnabled = _repeatUntil.IsChecked == true;
        _everyLbl.Text = Loc.T("cal.rep.every"); _everyLbl.VerticalAlignment = VerticalAlignment.Center;
        _repeatBox.Spacing = 8;
        _repeatBox.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _repeat, _everyLbl, _interval } });
        _repeatBox.Children.Add(_weekdays);
        _repeatBox.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _repeatUntil, _untilD } });

        // Colori
        foreach (var hex in CalUi.Palette)
        {
            var b = new Button { Width = 26, Height = 26, Padding = new Thickness(0), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(13), Background = CalUi.Br(hex), BorderThickness = new Thickness(2), Tag = hex };
            b.Click += (_, _) => { _color = hex; PaintSwatches(); };
            _swatches.Children.Add(b);
        }

        // Priorità (attività)
        foreach (var key in new[] { "cal.prio.none", "cal.prio.low", "cal.prio.med", "cal.prio.high" }) _priority.Items.Add(new ComboBoxItem { Content = Loc.T(key) });
        _priority.SelectedIndex = 0; _priority.MinWidth = 160;

        // Promemoria
        foreach (var m in Presets) _preset.Items.Add(new ComboBoxItem { Content = ReminderText(m), Tag = m });
        _preset.SelectedIndex = 3; _preset.MinWidth = 220;
        var add = new Button { Content = Loc.T("cal.rem.add"), Padding = new Thickness(12, 6) };
        add.Click += (_, _) =>
        {
            if (_preset.SelectedItem is ComboBoxItem { Tag: int m } && !_reminders.Contains(m)) { _reminders.Add(m); _reminders.Sort(); RefreshChips(); }
        };

        // Link e documento
        var openLink = new Button { Content = Loc.T("cal.edit.open"), Padding = new Thickness(12, 6) };
        openLink.Click += (_, _) => CalActions.OpenLink(_link.Text ?? "");
        var linkRow = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 8, Children = { _link, openLink } };
        Grid.SetColumn(openLink, 1);
        var browse = new Button { Content = Loc.T("cal.edit.browse"), Padding = new Thickness(12, 6) };
        browse.Click += async (_, _) =>
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = Loc.T("dlg.open.title"), AllowMultiple = false });
            if (files.Count > 0 && files[0].TryGetLocalPath() is { } p) _doc.Text = p;
        };
        var openDoc = new Button { Content = Loc.T("cal.edit.open"), Padding = new Thickness(12, 6) };
        openDoc.Click += (_, _) => { if (!CalActions.OpenDocument(_doc.Text ?? "")) _error.Text = Loc.T("cal.err.doc"); };
        var docRow = new Grid { ColumnDefinitions = new("*,Auto,Auto"), ColumnSpacing = 8, Children = { _doc, browse, openDoc } };
        Grid.SetColumn(browse, 1); Grid.SetColumn(openDoc, 2);

        _error.Foreground = CalUi.Now; _error.FontSize = 12; _error.TextWrapping = TextWrapping.Wrap;

        // Piè di pagina
        _delete.Content = Loc.T("cal.edit.delete"); _delete.Foreground = CalUi.Now; _delete.Padding = new Thickness(14, 8); _delete.IsVisible = !_isNew;
        _delete.Click += async (_, _) => await DeleteAsync();
        var cancel = new Button { Content = Loc.T("btn.cancel"), Padding = new Thickness(16, 8) };
        cancel.Click += (_, _) => Close();
        var save = new Button { Content = Loc.T("btn.save"), Padding = new Thickness(22, 8), Background = CalUi.Accent, Foreground = CalUi.White, FontWeight = FontWeight.SemiBold };
        save.Click += (_, _) => Save();
        var footer = new Grid { ColumnDefinitions = new("Auto,*,Auto,Auto"), Margin = new Thickness(24, 12), ColumnSpacing = 8 };
        footer.Children.Add(_delete);
        Grid.SetColumn(cancel, 2); Grid.SetColumn(save, 3); footer.Children.Add(cancel); footer.Children.Add(save);

        // Corpo
        var kindRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, IsVisible = _isNew, Children = { _kindEvent, _kindTask } };
        _eventOnly.Spacing = 14;
        _eventOnly.Children.Add(Field("cal.edit.repeat", _repeatBox));
        _eventOnly.Children.Add(Field("cal.edit.location", _location));
        _taskOnly.Spacing = 14;
        _taskOnly.Children.Add(Field("cal.edit.priority", _priority));

        var body = new StackPanel { Spacing = 14, Margin = new Thickness(24, 20, 24, 8) };
        body.Children.Add(kindRow);
        body.Children.Add(_title);
        body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20, Children = { _allDay, _noDue } });
        body.Children.Add(when);
        body.Children.Add(_eventOnly);
        body.Children.Add(_taskOnly);
        body.Children.Add(Field("cal.edit.color", _swatches));
        body.Children.Add(Field("cal.edit.reminders", new StackPanel { Spacing = 8, Children = { _chips, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _preset, add } } } }));
        body.Children.Add(Field("cal.edit.link", linkRow));
        body.Children.Add(Field("cal.edit.doc", docRow));
        body.Children.Add(Field("cal.edit.notes", _notes));
        body.Children.Add(_error);

        var dock = new DockPanel();
        var bar = new Border { Child = footer, BorderBrush = CalUi.Border, BorderThickness = new Thickness(0, 1, 0, 0), Background = CalUi.Bg };
        DockPanel.SetDock(bar, Dock.Bottom);
        dock.Children.Add(bar);
        dock.Children.Add(new ScrollViewer { Content = body });
        Content = dock;
    }

    public static string DurationText(int m) => m switch
    {
        < 60 => string.Format(Loc.T("cal.dur.min"), m),
        < 1440 => string.Format(Loc.T(m == 60 ? "cal.dur.hour" : "cal.dur.hours"), m / 60),
        < 10080 => string.Format(Loc.T(m == 1440 ? "cal.dur.day" : "cal.dur.days"), m / 1440),
        _ => string.Format(Loc.T(m == 10080 ? "cal.dur.week" : "cal.dur.weeks"), m / 10080),
    };

    public static string ReminderText(int m) => m == 0 ? Loc.T("cal.rem.atstart") : string.Format(Loc.T("cal.rem.before"), DurationText(m));

    private void PaintSwatches()
    {
        foreach (Button b in _swatches.Children)
            b.BorderBrush = string.Equals((string?)b.Tag, _color, StringComparison.OrdinalIgnoreCase) ? CalUi.Ink : Brushes.Transparent;
    }

    private void RefreshChips()
    {
        _chips.Children.Clear();
        if (_reminders.Count == 0)
            _chips.Children.Add(new TextBlock { Text = Loc.T("cal.rem.none"), Foreground = CalUi.Faint, FontSize = 12.5 });
        foreach (var m in _reminders.ToList())
        {
            var x = new Button { Content = "✕", Padding = new Thickness(6, 0), FontSize = 11, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = CalUi.Muted };
            var mm = m; x.Click += (_, _) => { _reminders.Remove(mm); RefreshChips(); };
            _chips.Children.Add(new Border
            {
                Background = CalUi.AccentSoft, CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 3, 4, 3), Margin = new Thickness(0, 0, 6, 6),
                Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { new TextBlock { Text = "🔔 " + ReminderText(m), VerticalAlignment = VerticalAlignment.Center, FontSize = 12.5, Foreground = CalUi.Ink }, x } },
            });
        }
    }

    private RepeatKind CurrentRepeat => _repeat.SelectedItem is ComboBoxItem { Tag: RepeatKind k } ? k : RepeatKind.None;

    private void ApplyKind()
    {
        var task = _asTask;
        _eventOnly.IsVisible = !task; _taskOnly.IsVisible = task;
        _allDay.IsVisible = !task; _noDue.IsVisible = task;
        var timed = task ? true : _allDay.IsChecked != true;
        var hasDate = !(task && _noDue.IsChecked == true);
        _startD.IsEnabled = hasDate; _startT.IsEnabled = hasDate && timed;
        _startT.IsVisible = timed || !task;
        _endD.IsEnabled = !task; _endT.IsEnabled = !task && _allDay.IsChecked != true;
        _endBox.IsVisible = !task;
        _weekdays.IsVisible = CurrentRepeat == RepeatKind.Weekly;
        _interval.IsVisible = _everyLbl.IsVisible = CurrentRepeat != RepeatKind.None;
        _repeatUntil.IsEnabled = CurrentRepeat != RepeatKind.None;
        _untilD.IsEnabled = CurrentRepeat != RepeatKind.None && _repeatUntil.IsChecked == true;
        Title = Loc.T(_isNew ? "cal.edit.new" : task ? "cal.edit.task" : "cal.edit.event");
    }

    private void KeepEndAfterStart()
    {
        if (_asTask || _startD.SelectedDate is not { } sd || _endD.SelectedDate is not { } ed) return;
        var s = sd.Date + (_startT.SelectedTime ?? TimeSpan.Zero); var e = ed.Date + (_endT.SelectedTime ?? TimeSpan.Zero);
        if (e >= s) return;
        var ne = s.AddMinutes(_s.DefaultDurationMinutes);
        _endD.SelectedDate = ne.Date; _endT.SelectedTime = ne.TimeOfDay;
    }

    // ── Dati ─────────────────────────────────────────────────────────────────────────────

    private void Load()
    {
        if (_event is { } e)
        {
            _title.Text = e.Title; _location.Text = e.Location; _notes.Text = e.Notes; _link.Text = e.Link; _doc.Text = e.Document;
            _allDay.IsChecked = e.AllDay;
            _startD.SelectedDate = e.Start.Date; _startT.SelectedTime = e.Start.TimeOfDay;
            _endD.SelectedDate = e.End.Date; _endT.SelectedTime = e.AllDay ? e.Start.TimeOfDay.Add(TimeSpan.FromHours(1)) : e.End.TimeOfDay;
            _reminders.AddRange(e.Reminders);
            if (e.Repeat is { } r)
            {
                _repeat.SelectedIndex = Math.Max(0, (int)r.Kind); _interval.Value = Math.Max(1, r.Interval);
                var mask = r.Days == 0 ? 1 << (int)e.Start.DayOfWeek : r.Days;
                foreach (var t in _dayToggles) t.IsChecked = (mask & (1 << (int)(DayOfWeek)t.Tag!)) != 0;
                if (r.Until is { } u) { _repeatUntil.IsChecked = true; _untilD.SelectedDate = u.Date; }
            }
            else foreach (var t in _dayToggles) t.IsChecked = (DayOfWeek)t.Tag! == e.Start.DayOfWeek;
        }
        else if (_task is { } t)
        {
            _title.Text = t.Title; _notes.Text = t.Notes; _link.Text = t.Link; _doc.Text = t.Document;
            _priority.SelectedIndex = Math.Clamp(t.Priority, 0, 3); _reminders.AddRange(t.Reminders);
            _noDue.IsChecked = t.Due is null;
            var due = t.Due ?? DateTime.Today.AddHours(_s.DefaultTaskHour);
            _startD.SelectedDate = due.Date; _startT.SelectedTime = t.HasTime ? due.TimeOfDay : TimeSpan.FromHours(_s.DefaultTaskHour);
            _allDay.IsChecked = t.Due is not null && !t.HasTime;
            _endD.SelectedDate = due.Date; _endT.SelectedTime = due.TimeOfDay;
            foreach (var d in _dayToggles) d.IsChecked = (DayOfWeek)d.Tag! == due.DayOfWeek;
        }
        _untilD.SelectedDate ??= (_startD.SelectedDate ?? DateTime.Today).AddMonths(3);
        PaintSwatches(); RefreshChips(); ApplyKind();
        if (_asTask && _task is { Due: not null, HasTime: false }) _startT.IsVisible = false;
        _title.Focus();
    }

    private void Save()
    {
        var title = (_title.Text ?? "").Trim();
        if (title == "") { _error.Text = Loc.T("cal.err.title"); _title.Focus(); return; }
        var link = CalActions.NormalizeLink(_link.Text ?? "");
        if (link != "" && !CalActions.IsSafeLink(link)) { _error.Text = Loc.T("cal.err.link"); return; }

        if (!_asTask)
        {
            var e = _event ?? new CalendarEntry();
            var sd = (_startD.SelectedDate ?? DateTime.Today).Date; var ed = (_endD.SelectedDate ?? sd).Date;
            e.AllDay = _allDay.IsChecked == true;
            e.Start = e.AllDay ? sd : sd + (_startT.SelectedTime ?? TimeSpan.Zero);
            e.End = e.AllDay ? ed : ed + (_endT.SelectedTime ?? TimeSpan.Zero);
            if (e.End < e.Start) { _error.Text = Loc.T("cal.err.range"); return; }
            e.Title = title; e.Location = (_location.Text ?? "").Trim(); e.Notes = _notes.Text ?? ""; e.Link = link; e.Document = (_doc.Text ?? "").Trim();
            e.Color = _color; e.Reminders = _reminders.ToList();
            var kind = CurrentRepeat;
            if (kind == RepeatKind.None) e.Repeat = null;
            else
            {
                var r = new Recurrence { Kind = kind, Interval = (int)(_interval.Value ?? 1) };
                if (kind == RepeatKind.Weekly)
                {
                    foreach (var t in _dayToggles) if (t.IsChecked == true) r.Days |= 1 << (int)(DayOfWeek)t.Tag!;
                    if (r.Days == 0) r.Days = 1 << (int)e.Start.DayOfWeek;
                }
                if (_repeatUntil.IsChecked == true && _untilD.SelectedDate is { } u)
                {
                    if (u.Date < e.Start.Date) { _error.Text = Loc.T("cal.err.until"); return; }
                    r.Until = u.Date;
                }
                e.Repeat = r;
            }
            _store.Save(e);
        }
        else
        {
            var t = _task ?? new CalendarTask();
            t.Title = title; t.Notes = _notes.Text ?? ""; t.Link = link; t.Document = (_doc.Text ?? "").Trim(); t.Color = _color;
            t.Priority = Math.Max(0, _priority.SelectedIndex); t.Reminders = _reminders.ToList();
            if (_noDue.IsChecked == true) { t.Due = null; t.HasTime = false; }
            else
            {
                var sd = (_startD.SelectedDate ?? DateTime.Today).Date;
                t.HasTime = _allDay.IsChecked != true;
                t.Due = t.HasTime ? sd + (_startT.SelectedTime ?? TimeSpan.Zero) : sd;
            }
            if (t.Due is null) t.Reminders = [];
            _store.Save(t);
        }
        _saved = true;
        Close();
    }

    private async Task DeleteAsync()
    {
        if (_event is { } e)
        {
            if (e.IsRecurring)
            {
                var c = await CalActions.ChooseAsync(this, Loc.T("cal.edit.delete"), Loc.T("cal.del.series"), Loc.T("cal.del.occurrence"), Loc.T("cal.del.all"), Loc.T("btn.cancel"));
                if (c == 0) _store.SkipOccurrence(e.Id, _occ ?? e.Start);
                else if (c == 1) _store.DeleteEvent(e.Id);
                else return;
            }
            else
            {
                if (await CalActions.ChooseAsync(this, Loc.T("cal.edit.delete"), Loc.T("cal.del.confirm"), Loc.T("cal.edit.delete"), Loc.T("btn.cancel")) != 0) return;
                _store.DeleteEvent(e.Id);
            }
        }
        else if (_task is { } t)
        {
            if (await CalActions.ChooseAsync(this, Loc.T("cal.edit.delete"), Loc.T("cal.del.confirm"), Loc.T("cal.edit.delete"), Loc.T("btn.cancel")) != 0) return;
            _store.DeleteTask(t.Id);
        }
        _saved = true;
        Close();
    }
}
