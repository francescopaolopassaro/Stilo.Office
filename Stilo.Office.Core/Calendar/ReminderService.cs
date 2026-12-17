using System.Text.Json;

namespace Stilo.Office.Core.Calendar;

/// <summary>Un promemoria scattato: contiene tutto ciò che serve per mostrarlo e per aprire link e documento.</summary>
public sealed record ReminderItem(
    Guid SourceId, bool IsTask, string Title, DateTime When, int MinutesBefore,
    string Location, string Notes, string Link, string Document, string Color, bool AllDay);

/// <summary>
/// Motore dei promemoria: ogni 20 secondi cerca i promemoria scattati dall'ultimo controllo (ricordato su disco,
/// così quelli persi con l'app chiusa vengono recuperati) e rimanda quelli rinviati (snooze).
/// </summary>
public sealed class ReminderService : IDisposable
{
    private sealed class State
    {
        public DateTime LastCheck { get; set; } = DateTime.MinValue;
        public List<Snoozed> Snoozed { get; set; } = [];
    }

    private sealed class Snoozed
    {
        public DateTime Until { get; set; }
        public ReminderItem Item { get; set; } = null!;
    }

    private readonly CalendarStore _store;
    private readonly object _gate = new();
    private State _state = new();
    private Timer? _timer;

    public static ReminderService Instance { get; } = new(CalendarStore.Instance);

    /// <summary>Scatta (su un thread qualsiasi) quando un promemoria è dovuto.</summary>
    public event Action<ReminderItem>? Due;

    /// <summary>Impostazioni lette a ogni controllo (così le modifiche valgono subito).</summary>
    public Func<CalendarSettings> Settings { get; set; } = () => CalendarSettings.Current;

    public ReminderService(CalendarStore store) => _store = store;

    public void Start()
    {
        if (_timer is not null) return;
        _state = LoadState();
        var s = Settings();
        var floor = DateTime.Now.AddHours(-s.CatchUpHours);
        if (_state.LastCheck < floor) _state.LastCheck = s.CatchUpHours > 0 ? floor : DateTime.Now;
        _timer = new Timer(_ => Tick(), null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(20));
    }

    public void Dispose() { _timer?.Dispose(); _timer = null; SaveState(); }

    /// <summary>Rimanda il promemoria di <paramref name="minutes"/> minuti.</summary>
    public void Snooze(ReminderItem item, int minutes)
    {
        lock (_gate) { _state.Snoozed.Add(new Snoozed { Until = DateTime.Now.AddMinutes(Math.Max(1, minutes)), Item = item }); SaveState(); }
    }

    /// <summary>Esegue subito un controllo (usato dai test e dopo le modifiche).</summary>
    public void Tick()
    {
        var fire = new List<ReminderItem>();
        try
        {
            var s = Settings();
            var now = DateTime.Now;
            lock (_gate)
            {
                var from = _state.LastCheck;
                _state.LastCheck = now;
                if (s.RemindersEnabled)
                {
                    foreach (var o in _store.Query(from, now.AddDays(8)))
                        foreach (var m in o.Entry.Reminders.Distinct())
                        {
                            var at = (o.Entry.AllDay ? o.Start.Date.AddHours(s.DefaultTaskHour) : o.Start).AddMinutes(-m);
                            if (at > from && at <= now)
                                fire.Add(new ReminderItem(o.Entry.Id, false, o.Entry.Title, o.Start, m, o.Entry.Location, o.Entry.Notes, o.Entry.Link, o.Entry.Document, o.Entry.Color, o.Entry.AllDay));
                        }
                    foreach (var t in _store.Tasks())
                    {
                        if (t.Done || t.Due is not { } due || t.Reminders.Count == 0) continue;
                        var when = t.HasTime ? due : due.Date.AddHours(s.DefaultTaskHour);
                        foreach (var m in t.Reminders.Distinct())
                        {
                            var at = when.AddMinutes(-m);
                            if (at > from && at <= now)
                                fire.Add(new ReminderItem(t.Id, true, t.Title, when, m, "", t.Notes, t.Link, t.Document, t.Color, !t.HasTime));
                        }
                    }
                }
                foreach (var z in _state.Snoozed.Where(z => z.Until <= now).ToList()) { fire.Add(z.Item); _state.Snoozed.Remove(z); }
                SaveState();
            }
        }
        catch (Exception ex) { Console.Error.WriteLine("[Stilo.Office] Promemoria: " + ex.Message); }

        foreach (var f in fire.OrderBy(f => f.When)) Due?.Invoke(f);
    }

    private static State LoadState()
    {
        try { if (File.Exists(CalendarPaths.StateFile)) return JsonSerializer.Deserialize<State>(File.ReadAllText(CalendarPaths.StateFile), CalendarJson.Options) ?? new(); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new();
    }

    private void SaveState()
    {
        try { Directory.CreateDirectory(CalendarPaths.Dir); CalendarStore.WriteAtomic(CalendarPaths.StateFile, JsonSerializer.Serialize(_state, CalendarJson.Options)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
