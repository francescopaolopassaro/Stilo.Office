using System.Text.Json;
using System.Text.Json.Serialization;

namespace Stilo.Office.Core.Calendar;

public enum RepeatKind { None, Daily, Weekly, Monthly, Yearly }

/// <summary>Regola di ripetizione di un evento.</summary>
public sealed class Recurrence
{
    public RepeatKind Kind { get; set; }
    public int Interval { get; set; } = 1;
    /// <summary>Settimanale: maschera dei giorni (bit = <see cref="DayOfWeek"/>); 0 = stesso giorno dell'inizio.</summary>
    public int Days { get; set; }
    public DateTime? Until { get; set; }
}

/// <summary>Evento di calendario (date in ora locale).</summary>
public sealed class CalendarEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Location { get; set; } = "";
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public bool AllDay { get; set; }
    public string Color { get; set; } = "";
    /// <summary>Collegamento (https://…) aperto dal promemoria.</summary>
    public string Link { get; set; } = "";
    /// <summary>Documento associato (percorso di un file), aperto da Stilo Office se supportato.</summary>
    public string Document { get; set; } = "";
    /// <summary>Minuti di anticipo dei promemoria (0 = all'inizio).</summary>
    public List<int> Reminders { get; set; } = [];
    public Recurrence? Repeat { get; set; }
    /// <summary>Occorrenze escluse (data di inizio) di un evento ripetuto.</summary>
    public List<DateTime> Exceptions { get; set; } = [];

    [JsonIgnore] public bool IsRecurring => Repeat is { Kind: not RepeatKind.None };
}

/// <summary>Attività (to-do), con scadenza facoltativa.</summary>
public sealed class CalendarTask
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTime? Due { get; set; }
    /// <summary>La scadenza ha un orario (altrimenti vale tutto il giorno).</summary>
    public bool HasTime { get; set; }
    public bool Done { get; set; }
    public DateTime? DoneAt { get; set; }
    /// <summary>0 nessuna, 1 bassa, 2 media, 3 alta.</summary>
    public int Priority { get; set; }
    public string Color { get; set; } = "";
    public string Link { get; set; } = "";
    public string Document { get; set; } = "";
    public List<int> Reminders { get; set; } = [];
}

/// <summary>Un'occorrenza concreta (con le ripetizioni espanse) di un evento.</summary>
public sealed record Occurrence(CalendarEntry Entry, DateTime Start, DateTime End)
{
    public bool OverlapsDay(DateTime day) => Start < day.Date.AddDays(1) && (End > day.Date || Start.Date == day.Date);
}

/// <summary>Contenuto di un file mensile (o di ricorrenti / senza-data).</summary>
public sealed class CalendarFile
{
    public int Version { get; set; } = 1;
    public List<CalendarEntry> Events { get; set; } = [];
    public List<CalendarTask> Tasks { get; set; } = [];
}

internal static class CalendarJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };
}
