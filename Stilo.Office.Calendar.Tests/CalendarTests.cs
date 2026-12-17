using Stilo.Office.Core.Calendar;
using Xunit;

namespace Stilo.Office.Calendar.Tests;

public sealed class CalendarTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "stilo-cal-" + Guid.NewGuid().ToString("N"));

    public CalendarTests() { CalendarPaths.Override(_dir); }

    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private static CalendarStore NewStore() => new();

    private static CalendarEntry Ev(string title, DateTime s, int minutes = 60) =>
        new() { Title = title, Start = s, End = s.AddMinutes(minutes) };

    [Fact]
    public void Saves_one_file_per_month()
    {
        var st = NewStore();
        st.Save(Ev("a", new DateTime(2026, 12, 3, 9, 0, 0)));
        st.Save(Ev("b", new DateTime(2027, 1, 5, 9, 0, 0)));
        Assert.True(File.Exists(Path.Combine(_dir, "2026-12.json")));
        Assert.True(File.Exists(Path.Combine(_dir, "2027-01.json")));
    }

    [Fact]
    public void Reloads_from_disk_and_moves_between_months()
    {
        var st = NewStore();
        var e = Ev("a", new DateTime(2026, 12, 3, 9, 0, 0));
        st.Save(e);
        e.Start = new DateTime(2027, 2, 1, 9, 0, 0); e.End = e.Start.AddHours(1);
        st.Save(e);
        Assert.False(File.Exists(Path.Combine(_dir, "2026-12.json")));
        var again = NewStore();
        var found = again.Query(new DateTime(2027, 2, 1), new DateTime(2027, 2, 2));
        Assert.Single(found);
        Assert.Equal("a", found[0].Entry.Title);
    }

    [Fact]
    public void Weekly_recurrence_expands_and_honours_exceptions_and_until()
    {
        var st = NewStore();
        var e = Ev("stand-up", new DateTime(2026, 12, 1, 9, 0, 0), 30);   // martedì
        e.Repeat = new Recurrence { Kind = RepeatKind.Weekly, Until = new DateTime(2026, 12, 31) };
        st.Save(e);
        var all = st.Query(new DateTime(2026, 12, 1), new DateTime(2027, 2, 1));
        Assert.Equal(5, all.Count);   // 1, 8, 15, 22, 29 dicembre
        st.SkipOccurrence(e.Id, new DateTime(2026, 12, 8, 9, 0, 0));
        Assert.Equal(4, st.Query(new DateTime(2026, 12, 1), new DateTime(2027, 2, 1)).Count);
        Assert.True(File.Exists(Path.Combine(_dir, "ricorrenti.json")));
    }

    [Fact]
    public void Monthly_recurrence_far_in_the_future_is_found()
    {
        var st = NewStore();
        var e = Ev("rent", new DateTime(2020, 1, 31, 8, 0, 0));
        e.Repeat = new Recurrence { Kind = RepeatKind.Monthly };
        st.Save(e);
        var r = st.Query(new DateTime(2026, 12, 1), new DateTime(2027, 1, 1));
        Assert.Single(r);
        Assert.Equal(new DateTime(2026, 12, 31, 8, 0, 0), r[0].Start);
    }

    [Fact]
    public void Multi_day_all_day_event_covers_its_last_day()
    {
        var st = NewStore();
        var e = new CalendarEntry { Title = "trip", AllDay = true, Start = new DateTime(2026, 12, 10), End = new DateTime(2026, 12, 12) };
        st.Save(e);
        Assert.Single(st.Query(new DateTime(2026, 12, 12), new DateTime(2026, 12, 13)));
        Assert.Empty(st.Query(new DateTime(2026, 12, 13), new DateTime(2026, 12, 14)));
    }

    [Fact]
    public void Tasks_without_due_go_to_inbox_file()
    {
        var st = NewStore();
        st.Save(new CalendarTask { Title = "someday" });
        st.Save(new CalendarTask { Title = "dated", Due = new DateTime(2026, 12, 20) });
        Assert.True(File.Exists(Path.Combine(_dir, "senza-data.json")));
        Assert.True(File.Exists(Path.Combine(_dir, "2026-12.json")));
        Assert.Equal(2, NewStore().Tasks().Count);
    }

    [Theory]
    [InlineData("calendar.json")]
    [InlineData("calendar.ics")]
    public void Export_then_import_round_trips(string name)
    {
        var st = NewStore();
        var e = Ev("Riunione; con, virgole", new DateTime(2026, 12, 3, 9, 0, 0));
        e.Notes = "riga1\nriga2"; e.Location = "Roma"; e.Link = "https://example.com/x"; e.Document = @"C:\docs\a.docx";
        e.Reminders = [15, 60]; e.Repeat = new Recurrence { Kind = RepeatKind.Weekly, Days = (1 << 1) | (1 << 3) };
        st.Save(e);
        st.Save(new CalendarTask { Title = "t", Due = new DateTime(2026, 12, 4, 10, 0, 0), HasTime = true, Priority = 3, Done = true });
        var file = Path.Combine(_dir, name);
        st.Export(file);

        Directory.GetFiles(_dir, "*.json").Where(f => !f.EndsWith(name)).ToList().ForEach(File.Delete);
        var fresh = NewStore();
        var (ev, tk) = fresh.Import(file);
        Assert.Equal((1, 1), (ev, tk));
        var got = fresh.FindEvent(e.Id)!;
        Assert.Equal(e.Title, got.Title); Assert.Equal(e.Notes, got.Notes); Assert.Equal(e.Link, got.Link);
        Assert.Equal(e.Document, got.Document); Assert.Equal(e.Reminders, got.Reminders);
        Assert.Equal(RepeatKind.Weekly, got.Repeat!.Kind); Assert.Equal(e.Repeat.Days, got.Repeat.Days);
        var t = fresh.Tasks().Single();
        Assert.True(t.Done); Assert.Equal(3, t.Priority); Assert.True(t.HasTime);
    }

    [Fact]
    public void Reminder_fires_once_with_link_and_document()
    {
        var st = NewStore();
        var e = Ev("call", DateTime.Now.AddMinutes(10));
        e.Reminders = [15]; e.Link = "https://x.test"; e.Document = "a.docx";
        st.Save(e);
        var svc = new ReminderService(st) { Settings = () => new CalendarSettings { CatchUpHours = 1 } };
        var fired = new List<ReminderItem>();
        svc.Due += fired.Add;
        svc.Start();
        svc.Tick();
        svc.Tick();
        Assert.Single(fired);
        Assert.Equal("https://x.test", fired[0].Link); Assert.Equal("a.docx", fired[0].Document);
        svc.Dispose();
    }

    [Fact]
    public void Settings_normalize_and_roundtrip()
    {
        var s = new CalendarSettings { DayStartHour = 30, SlotMinutes = 7, HourHeight = 1 };
        s.Save();
        var l = CalendarSettings.Load();
        Assert.InRange(l.DayStartHour, 0, 22); Assert.Equal(30, l.SlotMinutes); Assert.True(l.HourHeight >= 32);
        Assert.Equal(CalendarPaths.UserName, l.User);
    }
}

public sealed class ClockModeTests
{
    [Fact]
    public void Clock_modes_resolve_to_24_or_12_hours()
    {
        Assert.True(new CalendarSettings { ClockMode = 1 }.Use24Hours);
        Assert.False(new CalendarSettings { ClockMode = 2 }.Use24Hours);
        // automatico: 24 ore salvo che la lingua sia l'inglese (nei test la lingua predefinita è l'italiano)
        Assert.Equal(Stilo.Office.Core.Loc.Instance.Code != "en", new CalendarSettings { ClockMode = 0 }.Use24Hours);
    }
}
