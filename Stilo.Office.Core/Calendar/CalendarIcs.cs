using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Stilo.Office.Core.Calendar;

/// <summary>Lettura/scrittura iCalendar (.ics) per scambiare eventi e attività con altri calendari.</summary>
public static class CalendarIcs
{
    private const string Dt = "yyyyMMdd'T'HHmmss", D = "yyyyMMdd";

    public static string Write(CalendarFile f)
    {
        var sb = new StringBuilder();
        void L(string s) => Fold(sb, s);
        L("BEGIN:VCALENDAR"); L("VERSION:2.0"); L("PRODID:-//Stilo Office//Calendar//IT"); L("CALSCALE:GREGORIAN");
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        foreach (var e in f.Events)
        {
            L("BEGIN:VEVENT"); L("UID:" + e.Id + "@stilo"); L("DTSTAMP:" + stamp);
            if (e.AllDay) { L("DTSTART;VALUE=DATE:" + e.Start.ToString(D)); L("DTEND;VALUE=DATE:" + e.End.Date.AddDays(1).ToString(D)); }
            else { L("DTSTART:" + e.Start.ToString(Dt)); L("DTEND:" + e.End.ToString(Dt)); }
            L("SUMMARY:" + Esc(e.Title));
            if (e.Notes != "") L("DESCRIPTION:" + Esc(e.Notes));
            if (e.Location != "") L("LOCATION:" + Esc(e.Location));
            if (e.Link != "") L("URL:" + e.Link);
            if (e.Document != "") L("X-STILO-DOCUMENT:" + Esc(e.Document));
            if (e.Color != "") L("X-STILO-COLOR:" + e.Color);
            if (e.Repeat is { Kind: not RepeatKind.None } r)
            {
                var rule = "RRULE:FREQ=" + r.Kind.ToString().ToUpperInvariant().Replace("DAILY", "DAILY") + ";INTERVAL=" + Math.Max(1, r.Interval);
                if (r.Kind == RepeatKind.Weekly && r.Days != 0)
                    rule += ";BYDAY=" + string.Join(",", Enumerable.Range(0, 7).Where(i => (r.Days & (1 << i)) != 0).Select(i => new[] { "SU", "MO", "TU", "WE", "TH", "FR", "SA" }[i]));
                if (r.Until is { } u) rule += ";UNTIL=" + u.ToString(D);
                L(rule);
            }
            foreach (var x in e.Exceptions) L("EXDATE:" + x.ToString(Dt));
            foreach (var m in e.Reminders) Alarm(L, m, e.Title);
            L("END:VEVENT");
        }
        foreach (var t in f.Tasks)
        {
            L("BEGIN:VTODO"); L("UID:" + t.Id + "@stilo"); L("DTSTAMP:" + stamp); L("SUMMARY:" + Esc(t.Title));
            if (t.Notes != "") L("DESCRIPTION:" + Esc(t.Notes));
            if (t.Due is { } due) L(t.HasTime ? "DUE:" + due.ToString(Dt) : "DUE;VALUE=DATE:" + due.ToString(D));
            if (t.Priority > 0) L("PRIORITY:" + (t.Priority == 3 ? 1 : t.Priority == 2 ? 5 : 9));
            L("STATUS:" + (t.Done ? "COMPLETED" : "NEEDS-ACTION"));
            if (t.Link != "") L("URL:" + t.Link);
            if (t.Document != "") L("X-STILO-DOCUMENT:" + Esc(t.Document));
            if (t.Color != "") L("X-STILO-COLOR:" + t.Color);
            foreach (var m in t.Reminders) Alarm(L, m, t.Title);
            L("END:VTODO");
        }
        L("END:VCALENDAR");
        return sb.ToString();
    }

    private static void Alarm(Action<string> L, int minutes, string title)
    {
        L("BEGIN:VALARM"); L("ACTION:DISPLAY"); L("DESCRIPTION:" + Esc(title));
        L(minutes == 0 ? "TRIGGER:PT0S" : "TRIGGER:-PT" + minutes + "M"); L("END:VALARM");
    }

    private static string Esc(string s) => s.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r\n", "\\n").Replace("\n", "\\n");
    private static string Unesc(string s) => s.Replace("\\n", "\n").Replace("\\N", "\n").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\");

    private static void Fold(StringBuilder sb, string line)
    {
        var bytes = 0; var first = true;
        foreach (var rune in line.EnumerateRunes())
        {
            var n = rune.Utf8SequenceLength;
            if (bytes + n > (first ? 75 : 74)) { sb.Append("\r\n "); bytes = 0; first = false; }
            sb.Append(rune.ToString()); bytes += n;
        }
        sb.Append("\r\n");
    }

    public static CalendarFile Read(string text)
    {
        var result = new CalendarFile();
        var lines = new List<string>();
        foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            if (raw.StartsWith(' ') || raw.StartsWith('\t')) { if (lines.Count > 0) lines[^1] += raw[1..]; }
            else lines.Add(raw);
        }

        CalendarEntry? ev = null; CalendarTask? td = null; var inAlarm = false;
        foreach (var line in lines)
        {
            var idx = line.IndexOf(':'); if (idx < 0) continue;
            var head = line[..idx]; var val = line[(idx + 1)..];
            var name = head.Split(';')[0].ToUpperInvariant();
            var isDate = head.Contains("VALUE=DATE", StringComparison.OrdinalIgnoreCase) && !head.Contains("DATE-TIME", StringComparison.OrdinalIgnoreCase);

            switch (name)
            {
                case "BEGIN" when val == "VEVENT": ev = new CalendarEntry(); break;
                case "BEGIN" when val == "VTODO": td = new CalendarTask(); break;
                case "BEGIN" when val == "VALARM": inAlarm = true; break;
                case "END" when val == "VALARM": inAlarm = false; break;
                case "END" when val == "VEVENT" && ev is not null:
                    if (ev.End < ev.Start) ev.End = ev.Start;
                    if (ev.AllDay) ev.End = ev.End > ev.Start ? ev.End.Date.AddDays(-1) : ev.Start.Date;
                    result.Events.Add(ev); ev = null; break;
                case "END" when val == "VTODO" && td is not null: result.Tasks.Add(td); td = null; break;
                default:
                    if (inAlarm)
                    {
                        if (name == "TRIGGER") { var m = ParseTrigger(val); if (m is { } mm) (ev?.Reminders ?? td?.Reminders)?.Add(mm); }
                        break;
                    }
                    if (ev is not null) ApplyEvent(ev, name, head, val, isDate);
                    else if (td is not null) ApplyTask(td, name, val, isDate);
                    break;
            }
        }
        return result;
    }

    private static void ApplyEvent(CalendarEntry e, string name, string head, string val, bool isDate)
    {
        switch (name)
        {
            case "UID": e.Id = ToGuid(val); break;
            case "SUMMARY": e.Title = Unesc(val); break;
            case "DESCRIPTION": e.Notes = Unesc(val); break;
            case "LOCATION": e.Location = Unesc(val); break;
            case "URL": e.Link = val; break;
            case "X-STILO-DOCUMENT": e.Document = Unesc(val); break;
            case "X-STILO-COLOR": e.Color = val; break;
            case "DTSTART": if (ParseDate(val) is { } s) { e.Start = s; e.AllDay = isDate; if (e.End < s) e.End = s; } break;
            case "DTEND": if (ParseDate(val) is { } en) e.End = en; break;
            case "EXDATE": foreach (var p in val.Split(',')) if (ParseDate(p) is { } x) e.Exceptions.Add(x); break;
            case "RRULE": e.Repeat = ParseRule(val); break;
        }
    }

    private static void ApplyTask(CalendarTask t, string name, string val, bool isDate)
    {
        switch (name)
        {
            case "UID": t.Id = ToGuid(val); break;
            case "SUMMARY": t.Title = Unesc(val); break;
            case "DESCRIPTION": t.Notes = Unesc(val); break;
            case "URL": t.Link = val; break;
            case "X-STILO-DOCUMENT": t.Document = Unesc(val); break;
            case "X-STILO-COLOR": t.Color = val; break;
            case "DUE": if (ParseDate(val) is { } d) { t.Due = d; t.HasTime = !isDate; } break;
            case "STATUS": t.Done = val.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase); break;
            case "PRIORITY": if (int.TryParse(val, out var p) && p > 0) t.Priority = p <= 4 ? 3 : p == 5 ? 2 : 1; break;
        }
    }

    private static Guid ToGuid(string uid)
    {
        var s = uid.Split('@')[0];
        return Guid.TryParse(s, out var g) ? g : new Guid(MD5.HashData(Encoding.UTF8.GetBytes(uid)));
    }

    private static DateTime? ParseDate(string v)
    {
        v = v.Trim(); var utc = v.EndsWith('Z'); v = v.TrimEnd('Z');
        if (DateTime.TryParseExact(v, Dt, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return utc ? DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime() : dt;
        if (DateTime.TryParseExact(v, D, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d;
        return null;
    }

    private static int? ParseTrigger(string v)
    {
        v = v.Trim().ToUpperInvariant();
        var neg = v.StartsWith('-'); v = v.TrimStart('-', '+');
        if (!v.StartsWith('P')) return null;
        var total = 0; var num = ""; var time = false;
        foreach (var c in v[1..])
        {
            if (c == 'T') { time = true; continue; }
            if (char.IsDigit(c)) { num += c; continue; }
            if (!int.TryParse(num, out var n)) n = 0; num = "";
            total += c switch { 'W' => n * 10080, 'D' => n * 1440, 'H' => n * 60, 'M' when time => n, _ => 0 };
        }
        return neg || total == 0 ? total : null;   // solo i promemoria PRIMA dell'evento
    }

    private static Recurrence? ParseRule(string v)
    {
        var r = new Recurrence();
        foreach (var part in v.Split(';'))
        {
            var kv = part.Split('=', 2); if (kv.Length != 2) continue;
            switch (kv[0].ToUpperInvariant())
            {
                case "FREQ": r.Kind = kv[1].ToUpperInvariant() switch { "DAILY" => RepeatKind.Daily, "WEEKLY" => RepeatKind.Weekly, "MONTHLY" => RepeatKind.Monthly, "YEARLY" => RepeatKind.Yearly, _ => RepeatKind.None }; break;
                case "INTERVAL": if (int.TryParse(kv[1], out var i)) r.Interval = Math.Max(1, i); break;
                case "UNTIL": r.Until = ParseDate(kv[1]); break;
                case "BYDAY":
                    var codes = new[] { "SU", "MO", "TU", "WE", "TH", "FR", "SA" };
                    foreach (var c in kv[1].Split(',')) { var ix = Array.IndexOf(codes, c.Trim()[^Math.Min(2, c.Trim().Length)..]); if (ix >= 0) r.Days |= 1 << ix; }
                    break;
            }
        }
        return r.Kind == RepeatKind.None ? null : r;
    }
}
