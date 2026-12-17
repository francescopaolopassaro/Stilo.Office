using System.Text.Json;

namespace Stilo.Office.Core.Calendar;

/// <summary>
/// Archivio del calendario. Su disco: un file JSON per mese (<c>AAAA-MM.json</c>, eventi singoli per mese di inizio
/// e attività per mese di scadenza), più <c>ricorrenti.json</c> (eventi ripetuti) e <c>senza-data.json</c> (attività senza scadenza).
/// In memoria tutto è caricato una volta; a ogni modifica si riscrivono solo i file toccati (scrittura atomica).
/// </summary>
public sealed class CalendarStore
{
    private const string SeriesKey = "series", InboxKey = "inbox";

    private readonly object _gate = new();
    private readonly Dictionary<string, CalendarFile> _files = new();
    private bool _loaded;

    public static CalendarStore Instance { get; } = new();

    /// <summary>Qualcosa è cambiato (eventi, attività, importazione).</summary>
    public event Action? Changed;

    private static string MonthKey(DateTime d) => $"{d.Year:0000}-{d.Month:00}";

    private static string PathOf(string key) => key switch
    {
        SeriesKey => CalendarPaths.SeriesFile,
        InboxKey => CalendarPaths.InboxFile,
        _ => Path.Combine(CalendarPaths.Dir, key + ".json"),
    };

    private void EnsureLoaded()
    {
        if (_loaded) return;
        lock (_gate)
        {
            if (_loaded) return;
            try
            {
                Directory.CreateDirectory(CalendarPaths.Dir);
                foreach (var f in Directory.EnumerateFiles(CalendarPaths.Dir, "*.json"))
                {
                    var name = Path.GetFileNameWithoutExtension(f);
                    var key = name switch { "ricorrenti" => SeriesKey, "senza-data" => InboxKey, _ => name };
                    if (key != SeriesKey && key != InboxKey && !(name.Length == 7 && name[4] == '-' && int.TryParse(name[..4], out _) && int.TryParse(name[5..], out _))) continue;
                    try { _files[key] = JsonSerializer.Deserialize<CalendarFile>(File.ReadAllText(f), CalendarJson.Options) ?? new(); }
                    catch (JsonException) { /* file corrotto: viene ignorato (si riscrive alla prossima modifica) */ }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            _loaded = true;
        }
    }

    private CalendarFile FileOf(string key)
    {
        if (!_files.TryGetValue(key, out var f)) _files[key] = f = new CalendarFile();
        return f;
    }

    private static string KeyForEvent(CalendarEntry e) => e.IsRecurring ? SeriesKey : MonthKey(e.Start);
    private static string KeyForTask(CalendarTask t) => t.Due is { } d ? MonthKey(d) : InboxKey;

    // ── Lettura ───────────────────────────────────────────────────────────────────────────

    /// <summary>Occorrenze (ripetizioni espanse) che intersecano [da, a).</summary>
    public List<Occurrence> Query(DateTime from, DateTime to)
    {
        EnsureLoaded();
        var list = new List<Occurrence>();
        lock (_gate)
        {
            foreach (var f in _files.Values)
                foreach (var e in f.Events)
                    foreach (var o in Recurrences.Expand(e, from, to)) list.Add(o);
        }
        list.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.End.CompareTo(b.End));
        return list;
    }

    public List<CalendarTask> Tasks()
    {
        EnsureLoaded();
        lock (_gate) return _files.Values.SelectMany(f => f.Tasks).ToList();
    }

    public CalendarEntry? FindEvent(Guid id)
    {
        EnsureLoaded();
        lock (_gate) return _files.Values.SelectMany(f => f.Events).FirstOrDefault(e => e.Id == id);
    }

    public CalendarTask? FindTask(Guid id)
    {
        EnsureLoaded();
        lock (_gate) return _files.Values.SelectMany(f => f.Tasks).FirstOrDefault(t => t.Id == id);
    }

    // ── Scrittura ─────────────────────────────────────────────────────────────────────────

    /// <summary>Aggiunge o sostituisce un evento (ricollocandolo nel file del suo mese).</summary>
    public void Save(CalendarEntry e)
    {
        EnsureLoaded();
        if (e.End < e.Start) e.End = e.Start;
        lock (_gate)
        {
            var dirty = RemoveEventNoSave(e.Id);
            var key = KeyForEvent(e);
            FileOf(key).Events.Add(e);
            dirty.Add(key);
            Flush(dirty);
        }
        Changed?.Invoke();
    }

    public void Save(CalendarTask t)
    {
        EnsureLoaded();
        lock (_gate)
        {
            var dirty = RemoveTaskNoSave(t.Id);
            var key = KeyForTask(t);
            FileOf(key).Tasks.Add(t);
            dirty.Add(key);
            Flush(dirty);
        }
        Changed?.Invoke();
    }

    public void DeleteEvent(Guid id)
    {
        EnsureLoaded();
        lock (_gate) Flush(RemoveEventNoSave(id));
        Changed?.Invoke();
    }

    public void DeleteTask(Guid id)
    {
        EnsureLoaded();
        lock (_gate) Flush(RemoveTaskNoSave(id));
        Changed?.Invoke();
    }

    /// <summary>Esclude una singola occorrenza di un evento ripetuto.</summary>
    public void SkipOccurrence(Guid id, DateTime occurrenceStart)
    {
        var e = FindEvent(id);
        if (e is null) return;
        e.Exceptions.Add(occurrenceStart);
        Save(e);
    }

    private HashSet<string> RemoveEventNoSave(Guid id)
    {
        var dirty = new HashSet<string>();
        foreach (var (k, f) in _files) if (f.Events.RemoveAll(e => e.Id == id) > 0) dirty.Add(k);
        return dirty;
    }

    private HashSet<string> RemoveTaskNoSave(Guid id)
    {
        var dirty = new HashSet<string>();
        foreach (var (k, f) in _files) if (f.Tasks.RemoveAll(t => t.Id == id) > 0) dirty.Add(k);
        return dirty;
    }

    private void Flush(IEnumerable<string> keys)
    {
        foreach (var key in keys.ToList())
        {
            try
            {
                var f = FileOf(key);
                var path = PathOf(key);
                if (f.Events.Count == 0 && f.Tasks.Count == 0)
                {
                    _files.Remove(key);
                    if (File.Exists(path)) File.Delete(path);
                    continue;
                }
                Directory.CreateDirectory(CalendarPaths.Dir);
                f.Events.Sort((a, b) => a.Start.CompareTo(b.Start));
                WriteAtomic(path, JsonSerializer.Serialize(f, CalendarJson.Options));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine("[Stilo.Office] Calendario: salvataggio fallito: " + ex.Message);
            }
        }
    }

    internal static void WriteAtomic(string path, string text)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, text);
        File.Move(tmp, path, overwrite: true);
    }

    // ── Esportazione / importazione ───────────────────────────────────────────────────────

    public (int events, int tasks) Counts()
    {
        EnsureLoaded();
        lock (_gate) return (_files.Values.Sum(f => f.Events.Count), _files.Values.Sum(f => f.Tasks.Count));
    }

    /// <summary>Esporta tutto in JSON (<c>.json</c>) o iCalendar (<c>.ics</c>), secondo l'estensione.</summary>
    public void Export(string path)
    {
        EnsureLoaded();
        CalendarFile all;
        lock (_gate)
            all = new CalendarFile
            {
                Events = _files.Values.SelectMany(f => f.Events).OrderBy(e => e.Start).ToList(),
                Tasks = _files.Values.SelectMany(f => f.Tasks).ToList(),
            };
        var text = string.Equals(Path.GetExtension(path), ".ics", StringComparison.OrdinalIgnoreCase)
            ? CalendarIcs.Write(all)
            : JsonSerializer.Serialize(all, CalendarJson.Options);
        File.WriteAllText(path, text, new System.Text.UTF8Encoding(false));
    }

    /// <summary>Importa un file JSON di Stilo o iCalendar; gli elementi con lo stesso identificativo vengono sostituiti.</summary>
    public (int events, int tasks) Import(string path)
    {
        var text = File.ReadAllText(path);
        var data = string.Equals(Path.GetExtension(path), ".ics", StringComparison.OrdinalIgnoreCase)
            ? CalendarIcs.Read(text)
            : JsonSerializer.Deserialize<CalendarFile>(text, CalendarJson.Options) ?? new();
        EnsureLoaded();
        lock (_gate)
        {
            var dirty = new HashSet<string>();
            foreach (var e in data.Events)
            {
                if (e.End < e.Start) e.End = e.Start;
                dirty.UnionWith(RemoveEventNoSave(e.Id));
                var k = KeyForEvent(e); FileOf(k).Events.Add(e); dirty.Add(k);
            }
            foreach (var t in data.Tasks)
            {
                dirty.UnionWith(RemoveTaskNoSave(t.Id));
                var k = KeyForTask(t); FileOf(k).Tasks.Add(t); dirty.Add(k);
            }
            Flush(dirty);
        }
        Changed?.Invoke();
        return (data.Events.Count, data.Tasks.Count);
    }

    /// <summary>Ricarica da disco (per es. dopo una modifica esterna).</summary>
    public void Reload()
    {
        lock (_gate) { _files.Clear(); _loaded = false; }
        EnsureLoaded();
        Changed?.Invoke();
    }
}

/// <summary>Espansione delle ripetizioni.</summary>
public static class Recurrences
{
    public static IEnumerable<Occurrence> Expand(CalendarEntry e, DateTime from, DateTime to)
    {
        var dur = e.End - e.Start;
        if (!e.IsRecurring)
        {
            var end = e.AllDay ? e.End.Date.AddDays(1) : e.End;
            if (e.Start < to && (end > from || (dur == TimeSpan.Zero && e.Start >= from))) yield return new Occurrence(e, e.Start, e.End);
            yield break;
        }

        var r = e.Repeat!;
        var step = Math.Max(1, r.Interval);
        var limit = r.Until is { } u ? u.Date.AddDays(1) : DateTime.MaxValue;
        var span = from - dur - e.Start;
        long k0 = 0;
        if (span > TimeSpan.Zero)
        {
            k0 = r.Kind switch
            {
                RepeatKind.Daily => (long)(span.TotalDays / step) - 1,
                RepeatKind.Weekly => (long)(span.TotalDays / 7 / step) - 1,
                RepeatKind.Monthly => (long)(span.TotalDays / 31 / step) - 1,
                RepeatKind.Yearly => (long)(span.TotalDays / 366 / step) - 1,
                _ => 0,
            };
            if (k0 < 0) k0 = 0;
        }

        var weekAnchor = e.Start.Date.AddDays(-(((int)e.Start.DayOfWeek + 6) % 7));
        for (long k = k0, guard = 0; guard < 20000; k++, guard++)
        {
            if (r.Kind == RepeatKind.Weekly)
            {
                var mask = r.Days == 0 ? 1 << (int)e.Start.DayOfWeek : r.Days;
                var weekStart = weekAnchor.AddDays(k * step * 7);
                if (weekStart > to || weekStart >= limit) yield break;
                for (var i = 0; i < 7; i++)
                {
                    var day = weekStart.AddDays(i);
                    if ((mask & (1 << (int)day.DayOfWeek)) == 0) continue;
                    var s = day + e.Start.TimeOfDay;
                    if (s < e.Start || s >= limit) continue;
                    if (Emit(e, s, dur, from, to) is { } o) yield return o;
                }
                continue;
            }

            DateTime start;
            try
            {
                start = r.Kind switch
                {
                    RepeatKind.Daily => e.Start.AddDays(k * step),
                    RepeatKind.Monthly => e.Start.AddMonths((int)(k * step)),
                    RepeatKind.Yearly => e.Start.AddYears((int)(k * step)),
                    _ => DateTime.MaxValue,
                };
            }
            catch (ArgumentOutOfRangeException) { yield break; }
            if (start >= to || start >= limit) yield break;
            if (Emit(e, start, dur, from, to) is { } occ) yield return occ;
        }
    }

    private static Occurrence? Emit(CalendarEntry e, DateTime s, TimeSpan dur, DateTime from, DateTime to)
    {
        if (e.Exceptions.Any(x => x.Date == s.Date)) return null;
        var end = e.AllDay ? (s + dur).Date.AddDays(1) : s + dur;
        if (s >= to) return null;
        if (end <= from && !(dur == TimeSpan.Zero && s >= from)) return null;
        return new Occurrence(e, s, end);
    }
}
