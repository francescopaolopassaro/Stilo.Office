using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Core.Calendar;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Disponibilità del team (ferie, permessi, malattia), riunioni con luogo e sede, uffici e registro dei rischi.</summary>
public sealed class PlanningView : UserControl
{
    private readonly ProjectPlan _plan;
    private readonly StackPanel _host = new() { Spacing = 8, Margin = new Thickness(22, 8, 22, 28) };

    public event Action? Changed;
    /// <summary>Messaggio da mostrare all'utente (es. riunione inviata al Calendario).</summary>
    public event Action<string>? Notice;

    public PlanningView(ProjectPlan plan)
    {
        _plan = plan;
        Content = new ScrollViewer { Content = _host, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Reload();
    }

    private string Who(int? id) => _plan.Resources.FirstOrDefault(r => r.Id == id)?.Name ?? "–";
    private string OfficeName(int? id) => _plan.Offices.FirstOrDefault(o => o.Id == id)?.Name ?? "–";
    private void Update() { Reload(); Changed?.Invoke(); }

    private List<(string, object?)> People(bool none) =>
        (none ? new List<(string, object?)> { (Loc.T("prj.role.none"), null) } : new()).Concat(_plan.Resources.Select(r => (r.Name, (object?)r.Id))).ToList();
    private List<(string, object?)> Offices() =>
        new List<(string, object?)> { (Loc.T("prj.role.none"), null) }.Concat(_plan.Offices.Select(o => (o.Name, (object?)o.Id))).ToList();

    private async void AddHolidaysOfCountry()
    {
        var options = HolidayCatalog.Countries.Select(c => (HolidayCatalog.CountryName(c) + " (" + c + ")", (object?)c)).ToList();
        var code = _plan.Calendar.Country ?? HolidayCatalog.GuessCountry() ?? HolidayCatalog.Countries[0];
        var replace = false;
        var f = new FieldsWindow("prj.cal.addHolidaysTitle", [
            new Field { Label = "prj.cal.country", Kind = FieldKind.Combo, Options = options, Get = () => code, Set = v => code = (string)v! },
            new Field { Label = "prj.cal.replace", Kind = FieldKind.Check, Get = () => replace, Set = v => replace = (bool)v! },
        ]);
        if (!await PTable.Show(this, f)) return;
        string? region = null;
        var regions = HolidayCatalog.Regions(code);
        if (regions.Count > 0)
        {
            var ropts = new List<(string, object?)> { (Loc.T("prj.cal.noRegion"), null) };
            ropts.AddRange(regions.Select(r => (r.Name, (object?)r.Code)));
            var rf = new FieldsWindow("prj.cal.regionTitle", [new Field { Label = "prj.cal.region", Kind = FieldKind.Combo, Options = ropts, Get = () => _plan.Calendar.Region, Set = v => region = (string?)v }]);
            if (!await PTable.Show(this, rf)) return;
        }
        if (replace) { _plan.Calendar.Holidays.Clear(); _plan.Calendar.HolidayNames.Clear(); }
        var n = HolidayCatalog.Apply(_plan.Calendar, code, HolidayCatalog.YearsOf(_plan), id => Loc.T("prj.hol." + id), region);
        _plan.Schedule();
        Notice?.Invoke(Loc.T("prj.cal.added", n, HolidayCatalog.CountryName(code)));
        Update();
    }

    private async void AddHolidayDate()
    {
        var date = _plan.Today; var name = "";
        var f = new FieldsWindow("prj.cal.addDate", [
            new Field { Label = "prj.x.date", Kind = FieldKind.Date, Get = () => date, Set = v => date = (DateTime)v! },
            new Field { Label = "prj.x.name", Kind = FieldKind.Text, Get = () => name, Set = v => name = (string?)v ?? "" },
        ]);
        if (!await PTable.Show(this, f)) return;
        _plan.Calendar.Holidays.Add(date.Date);
        if (name.Trim().Length > 0) _plan.Calendar.HolidayNames[date.Date] = name.Trim();
        _plan.Schedule();
        Update();
    }

    private void CalendarSection()
    {
        _host.Children.Add(PTable.Section("prj.cal.title", "prj.cal.addDate", AddHolidayDate, AddHolidaysOfCountry, "prj.cal.addHolidays"));
        _host.Children.Add(new TextBlock { Text = Loc.T("prj.cal.help"), FontSize = 12, Foreground = PUi.Muted, TextWrapping = TextWrapping.Wrap });
        var row = new WrapPanel { Margin = new Thickness(0, 4) };
        var names = System.Globalization.CultureInfo.CurrentUICulture.DateTimeFormat.AbbreviatedDayNames;
        foreach (var d in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday })
        {
            var day = d; var cb = new CheckBox { Content = names[(int)d], IsChecked = _plan.Calendar.WorkingDays.Contains(d), Margin = new Thickness(0, 0, 12, 0) };
            cb.IsCheckedChanged += (_, _) =>
            {
                if (cb.IsChecked == true) _plan.Calendar.WorkingDays.Add(day);
                else if (_plan.Calendar.WorkingDays.Count > 1) _plan.Calendar.WorkingDays.Remove(day); else { cb.IsChecked = true; return; }
                _plan.Schedule(); Changed?.Invoke();
            };
            row.Children.Add(cb);
        }
        var hours = new NumericUpDown { Minimum = 1, Maximum = 24, Increment = 0.5M, FormatString = "0.##", Value = (decimal)_plan.Calendar.HoursPerDay, Width = 110, Margin = new Thickness(12, 0, 0, 0) };
        hours.ValueChanged += (_, _) => { _plan.Calendar.HoursPerDay = (double)(hours.Value ?? 8); Changed?.Invoke(); };
        row.Children.Add(new TextBlock { Text = Loc.T("prj.cal.hoursPerDay"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0), Foreground = PUi.Muted, FontSize = 12.5 });
        row.Children.Add(hours);
        var slack = new NumericUpDown { Minimum = 0, Maximum = 60, Increment = 1, FormatString = "0.##", Value = (decimal)_plan.CriticalSlackDays, Width = 110, Margin = new Thickness(12, 0, 0, 0) };
        slack.ValueChanged += (_, _) => { _plan.CriticalSlackDays = (double)(slack.Value ?? 0); _plan.Schedule(); Changed?.Invoke(); };
        row.Children.Add(new TextBlock { Text = Loc.T("prj.cal.criticalSlack"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0), Foreground = PUi.Muted, FontSize = 12.5 });
        row.Children.Add(slack);
        _host.Children.Add(row);

        const string HW = "1.2*,2.5*,1.2*,120";
        var list = new StackPanel();
        list.Children.Add(PTable.Row(HW, true, [Loc.T("prj.x.date"), Loc.T("prj.x.name"), Loc.T("prj.cal.weekday")], null));
        foreach (var h in _plan.Calendar.Holidays.OrderBy(h => h).Where(h => h >= _plan.Today.AddDays(-30)))
        {
            var date = h;
            _plan.Calendar.HolidayNames.TryGetValue(date, out var nm);
            list.Children.Add(PTable.Row(HW, false, [PUi.Date(date), nm ?? "–", date.ToString("dddd"), ""], PTable.Actions(("prj.delete", () => { _plan.Calendar.Holidays.Remove(date); _plan.Calendar.HolidayNames.Remove(date); _plan.Schedule(); Update(); }, true))));
        }
        if (_plan.Calendar.Holidays.Count == 0) list.Children.Add(PTable.Empty("prj.cal.none"));
        _host.Children.Add(new ScrollViewer { Content = list, MaxHeight = 260, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
    }

    public void Reload()
    {
        _host.Children.Clear();

        // ── dove lavora il team oggi ──
        _host.Children.Add(PTable.Section("prj.plan.today", null, null));
        var today = _plan.Today;
        var wrap = new WrapPanel();
        foreach (var r in _plan.Resources)
        {
            var away = _plan.Absences.FirstOrDefault(a => a.ResourceId == r.Id && a.Covers(today));
            var where = away != null ? Loc.T("prj.absence." + away.Kind.ToString().ToLowerInvariant())
                : r.WorkMode == WorkMode.Remote ? Loc.T("prj.workmode.remote")
                : r.OfficeId != null ? OfficeName(r.OfficeId) + (r.WorkMode == WorkMode.Hybrid ? " / " + Loc.T("prj.workmode.remote") : "") : Loc.T("prj.workmode." + r.WorkMode.ToString().ToLowerInvariant());
            wrap.Children.Add(PTable.Tile(r.Name, where, away != null ? PUi.Crit : PUi.Ink));
        }
        _host.Children.Add(wrap);
        if (_plan.Resources.Count == 0) _host.Children.Add(PTable.Empty("prj.team.noPeople"));

        // ── calendario e festività ──
        CalendarSection();

        // ── assenze ──
        const string AW = "2*,1.3*,1.2*,1.2*,1.6*,160";
        _host.Children.Add(PTable.Section("prj.plan.absences", "prj.plan.addAbsence", AddAbsence));
        _host.Children.Add(PTable.Row(AW, true, [Loc.T("prj.x.name"), Loc.T("prj.x.kind"), Loc.T("prj.x.from"), Loc.T("prj.x.to"), Loc.T("prj.x.notes")], null));
        foreach (var a in _plan.Absences.OrderBy(a => a.Start))
            _host.Children.Add(PTable.Row(AW, false, [Who(a.ResourceId), Loc.T("prj.absence." + a.Kind.ToString().ToLowerInvariant()), PUi.Date(a.Start), PUi.Date(a.End), a.Notes ?? ""],
                PTable.Actions(("prj.edit.short", () => EditAbsence(a), false), ("prj.delete", () => { _plan.Absences.Remove(a); Update(); }, true))));
        if (_plan.Absences.Count == 0) _host.Children.Add(PTable.Empty("prj.plan.noAbsences"));

        // ── riunioni ──
        const string MW = "2*,1.3*,1.4*,1.6*,1.2*,360";
        _host.Children.Add(new Border { Height = 14 });
        _host.Children.Add(PTable.Section("prj.plan.meetings", "prj.plan.addMeeting", AddMeeting));
        _host.Children.Add(PTable.Row(MW, true, [Loc.T("prj.x.title"), Loc.T("prj.x.date"), Loc.T("prj.x.place"), Loc.T("prj.x.attendees"), ""], null));
        foreach (var m in _plan.Meetings.OrderBy(m => m.Start))
        {
            var place = Loc.T("prj.place." + m.Place.ToString().ToLowerInvariant()) + (m.Place == MeetingPlace.Office && m.OfficeId != null ? " · " + OfficeName(m.OfficeId) : "");
            var missing = m.Attendees.Count(id => _plan.Absences.Any(a => a.ResourceId == id && a.Covers(m.Start)));
            var att = new TextBlock { Text = string.Join(", ", m.Attendees.Select(i => Who(i))) + (missing > 0 ? "  ⚠ " + Loc.T("prj.plan.absentCount", missing) : ""), FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Foreground = missing > 0 ? PUi.Crit : PUi.Ink };
            _host.Children.Add(PTable.Row(MW, false, [m.Title, m.Start.ToString("g", PUi.Culture) + " · " + m.Minutes + " min", place, att, ""],
                PTable.Actions(("prj.toCalendar.short", () => MeetingToCalendar(m), false), ("prj.edit.short", () => EditMeeting(m), false), ("prj.delete", () => { _plan.Meetings.Remove(m); Update(); }, true))));
        }
        if (_plan.Meetings.Count == 0) _host.Children.Add(PTable.Empty("prj.plan.noMeetings"));

        // ── uffici ──
        const string OW = "2*,3*,160";
        _host.Children.Add(new Border { Height = 14 });
        _host.Children.Add(PTable.Section("prj.plan.offices", "prj.plan.addOffice", AddOffice));
        _host.Children.Add(PTable.Row(OW, true, [Loc.T("prj.x.name"), Loc.T("prj.x.address")], null));
        foreach (var o in _plan.Offices)
            _host.Children.Add(PTable.Row(OW, false, [o.Name, o.Address ?? "", ""],
                PTable.Actions(("prj.edit.short", () => EditOffice(o), false), ("prj.delete", () => { _plan.Offices.Remove(o); foreach (var r in _plan.Resources.Where(r => r.OfficeId == o.Id)) r.OfficeId = null; foreach (var m in _plan.Meetings.Where(m => m.OfficeId == o.Id)) m.OfficeId = null; Update(); }, true))));
        if (_plan.Offices.Count == 0) _host.Children.Add(PTable.Empty("prj.plan.noOffices"));

        // ── rischi ──
        const string RW = "2.4*,0.9*,0.9*,0.8*,1.3*,1.1*,160";
        _host.Children.Add(new Border { Height = 14 });
        _host.Children.Add(PTable.Section("prj.plan.risks", "prj.plan.addRisk", AddRisk));
        _host.Children.Add(PTable.Row(RW, true, [Loc.T("prj.x.title"), Loc.T("prj.x.probability"), Loc.T("prj.x.impact"), Loc.T("prj.x.score"), Loc.T("prj.x.owner"), Loc.T("prj.x.status")], null));
        foreach (var r in _plan.Risks.OrderByDescending(r => r.Score))
        {
            var score = new Border { Background = PUi.Br(r.Score >= 15 ? "#C0392B" : r.Score >= 8 ? "#D9822B" : "#5BA36B"), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = r.Score.ToString(), Foreground = Brushes.White, FontWeight = FontWeight.SemiBold, FontSize = 12 } };
            _host.Children.Add(PTable.Row(RW, false, [r.Title, r.Probability, r.Impact, score, Who(r.OwnerId), Loc.T("prj.risk." + r.Status.ToString().ToLowerInvariant())],
                PTable.Actions(("prj.edit.short", () => EditRisk(r), false), ("prj.delete", () => { _plan.Risks.Remove(r); Update(); }, true))));
        }
        if (_plan.Risks.Count == 0) _host.Children.Add(PTable.Empty("prj.plan.noRisks"));
    }

    // ── assenze ──
    private IEnumerable<Field> AbsenceFields(Absence a) =>
    [
        new() { Label = "prj.x.name", Kind = FieldKind.Combo, Required = true, Options = People(false), Get = () => a.ResourceId == 0 ? null : a.ResourceId, Set = v => a.ResourceId = (int)v! },
        new() { Label = "prj.x.kind", Kind = FieldKind.Combo, Options = Enum.GetValues<AbsenceKind>().Select(k => (Loc.T("prj.absence." + k.ToString().ToLowerInvariant()), (object?)k)).ToList(), Get = () => a.Kind, Set = v => a.Kind = (AbsenceKind)v! },
        new() { Label = "prj.x.from", Kind = FieldKind.Date, Get = () => a.Start, Set = v => a.Start = (DateTime)v! },
        new() { Label = "prj.x.to", Kind = FieldKind.Date, Get = () => a.End, Set = v => a.End = (DateTime)v! },
        new() { Label = "prj.x.notes", Kind = FieldKind.Text, Get = () => a.Notes, Set = v => a.Notes = string.IsNullOrWhiteSpace((string?)v) ? null : (string)v! },
    ];
    private static string? AbsenceCheck(object?[] v) => (DateTime)v[3]! < (DateTime)v[2]! ? "prj.err.dates" : null;

    private async void AddAbsence()
    {
        if (_plan.Resources.Count == 0) { Notice?.Invoke(Loc.T("prj.team.noPeople")); return; }
        var a = new Absence { Id = ProjectPlan.NextId(_plan.Absences.Select(x => x.Id)), ResourceId = _plan.Resources[0].Id, Start = _plan.Today, End = _plan.Today };
        if (await PTable.Show(this, new FieldsWindow("prj.plan.absenceTitle", AbsenceFields(a), AbsenceCheck))) { _plan.Absences.Add(a); Update(); }
    }
    private async void EditAbsence(Absence a) { if (await PTable.Show(this, new FieldsWindow("prj.plan.absenceTitle", AbsenceFields(a), AbsenceCheck))) Update(); }

    // ── riunioni ──
    private IEnumerable<Field> MeetingFields(Meeting m) =>
    [
        new() { Label = "prj.x.title", Kind = FieldKind.Text, Required = true, Get = () => m.Title, Set = v => m.Title = (string)v! },
        new() { Label = "prj.x.date", Kind = FieldKind.Date, Get = () => m.Start.Date, Set = v => m.Start = ((DateTime)v!).Date + m.Start.TimeOfDay },
        new() { Label = "prj.plan.time", Kind = FieldKind.Time, Get = () => m.Start.TimeOfDay, Set = v => m.Start = m.Start.Date + (TimeSpan)v! },
        new() { Label = "prj.x.minutes", Kind = FieldKind.Number, Max = 1440, Get = () => (double)m.Minutes, Set = v => m.Minutes = Math.Max(5, (int)(double)v!) },
        new() { Label = "prj.x.place", Kind = FieldKind.Combo, Options = Enum.GetValues<MeetingPlace>().Select(k => (Loc.T("prj.place." + k.ToString().ToLowerInvariant()), (object?)k)).ToList(), Get = () => m.Place, Set = v => m.Place = (MeetingPlace)v! },
        new() { Label = "prj.plan.meetingOffice", Kind = FieldKind.Combo, Options = Offices(), Get = () => m.OfficeId, Set = v => m.OfficeId = m.Place == MeetingPlace.Office ? (int?)v : null },
        new() { Label = "prj.x.attendees", Kind = FieldKind.Multi, Options = People(false), Get = () => m.Attendees, Set = v => m.Attendees = (List<int>)v! },
        new() { Label = "prj.x.notes", Kind = FieldKind.Text, Get = () => m.Notes, Set = v => m.Notes = string.IsNullOrWhiteSpace((string?)v) ? null : (string)v! },
    ];

    private async void AddMeeting()
    {
        var m = new Meeting { Id = ProjectPlan.NextId(_plan.Meetings.Select(x => x.Id)), Start = _plan.Today.AddHours(10) };
        if (await PTable.Show(this, new FieldsWindow("prj.plan.meetingTitle", MeetingFields(m)))) { _plan.Meetings.Add(m); Update(); }
    }
    private async void EditMeeting(Meeting m) { if (await PTable.Show(this, new FieldsWindow("prj.plan.meetingTitle", MeetingFields(m)))) Update(); }

    private void MeetingToCalendar(Meeting m)
    {
        var store = CalendarStore.Instance;
        var e = (m.CalendarId is { } id ? store.FindEvent(id) : null) ?? new CalendarEntry();
        e.Title = m.Title;
        e.Start = m.Start; e.End = m.Start.AddMinutes(m.Minutes); e.AllDay = false;
        e.Location = m.Place switch { MeetingPlace.Office => OfficeName(m.OfficeId) is var n && n != "–" ? n : Loc.T("prj.place.office"), MeetingPlace.Remote => Loc.T("prj.place.remote"), _ => Loc.T("prj.place.online") };
        e.Notes = (m.Notes ?? "") + (m.Attendees.Count > 0 ? "\n" + string.Join(", ", m.Attendees.Select(i => Who(i))) : "");
        e.Color = "#5BA36B";
        e.Reminders = [15];
        store.Save(e);
        if (m.CalendarId != e.Id) { m.CalendarId = e.Id; Changed?.Invoke(); }
        Notice?.Invoke(Loc.T("prj.toCalendar.done", m.Title));
    }

    // ── uffici ──
    private IEnumerable<Field> OfficeFields(ProjectOffice o) =>
    [
        new() { Label = "prj.x.name", Kind = FieldKind.Text, Required = true, Get = () => o.Name, Set = v => o.Name = (string)v! },
        new() { Label = "prj.x.address", Kind = FieldKind.Text, Get = () => o.Address, Set = v => o.Address = string.IsNullOrWhiteSpace((string?)v) ? null : (string)v! },
    ];
    private async void AddOffice()
    {
        var o = new ProjectOffice { Id = ProjectPlan.NextId(_plan.Offices.Select(x => x.Id)) };
        if (await PTable.Show(this, new FieldsWindow("prj.plan.officeTitle", OfficeFields(o)))) { _plan.Offices.Add(o); Update(); }
    }
    private async void EditOffice(ProjectOffice o) { if (await PTable.Show(this, new FieldsWindow("prj.plan.officeTitle", OfficeFields(o)))) Update(); }

    // ── rischi ──
    private IEnumerable<Field> RiskFields(ProjectRisk r)
    {
        List<(string, object?)> Scale(string k) => Enumerable.Range(1, 5).Select(i => (i + " – " + Loc.T(k + i), (object?)i)).ToList();
        return
        [
            new() { Label = "prj.x.title", Kind = FieldKind.Text, Required = true, Get = () => r.Title, Set = v => r.Title = (string)v! },
            new() { Label = "prj.x.probability", Kind = FieldKind.Combo, Options = Scale("prj.risk.p"), Get = () => r.Probability, Set = v => r.Probability = (int)v! },
            new() { Label = "prj.x.impact", Kind = FieldKind.Combo, Options = Scale("prj.risk.i"), Get = () => r.Impact, Set = v => r.Impact = (int)v! },
            new() { Label = "prj.x.owner", Kind = FieldKind.Combo, Options = People(true), Get = () => r.OwnerId, Set = v => r.OwnerId = (int?)v },
            new() { Label = "prj.x.status", Kind = FieldKind.Combo, Options = Enum.GetValues<RiskStatus>().Select(k => (Loc.T("prj.risk." + k.ToString().ToLowerInvariant()), (object?)k)).ToList(), Get = () => r.Status, Set = v => r.Status = (RiskStatus)v! },
            new() { Label = "prj.x.mitigation", Kind = FieldKind.Multiline, Get = () => r.Mitigation, Set = v => r.Mitigation = string.IsNullOrWhiteSpace((string?)v) ? null : (string)v! },
        ];
    }
    private async void AddRisk()
    {
        var r = new ProjectRisk { Id = ProjectPlan.NextId(_plan.Risks.Select(x => x.Id)) };
        if (await PTable.Show(this, new FieldsWindow("prj.plan.riskTitle", RiskFields(r)))) { _plan.Risks.Add(r); Update(); }
    }
    private async void EditRisk(ProjectRisk r) { if (await PTable.Show(this, new FieldsWindow("prj.plan.riskTitle", RiskFields(r)))) Update(); }
}
