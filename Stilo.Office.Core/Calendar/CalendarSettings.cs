using System.Text.Json;

namespace Stilo.Office.Core.Calendar;

/// <summary>Impostazioni del calendario dell'utente corrente (file impostazioni.json nella sua cartella).</summary>
public sealed class CalendarSettings
{
    /// <summary>Utente del sistema a cui appartengono i dati (informativo).</summary>
    public string User { get; set; } = CalendarPaths.UserName;

    // Vista
    /// <summary>-1 = dalla lingua del sistema; altrimenti un <see cref="DayOfWeek"/>.</summary>
    public int FirstDay { get; set; } = -1;
    /// <summary>0 = automatico (24 ore in tutte le lingue tranne l'inglese), 1 = sempre 24 ore, 2 = sempre 12 ore (AM/PM).</summary>
    public int ClockMode { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool Use24Hours => ClockMode == 1 || (ClockMode == 0 && Loc.Instance.Code != "en");
    /// <summary>0 giorno, 1 settimana, 2 mese.</summary>
    public int DefaultView { get; set; } = 1;
    public int DayStartHour { get; set; } = 7;
    public int DayEndHour { get; set; } = 21;
    public int SlotMinutes { get; set; } = 30;
    public int SnapMinutes { get; set; } = 15;
    public double HourHeight { get; set; } = 56;
    public bool ShowWeekNumbers { get; set; } = true;
    public bool ShowWeekends { get; set; } = true;
    public bool ShowCompletedTasks { get; set; } = true;
    public bool ShowMiniMonth { get; set; } = true;
    public bool ShowNowLine { get; set; } = true;
    public double TaskPanelWidth { get; set; } = 340;

    // Nuovi elementi
    public int DefaultDurationMinutes { get; set; } = 60;
    public string DefaultColor { get; set; } = "#9C7434";
    public List<int> DefaultReminders { get; set; } = [15];
    public int DefaultTaskHour { get; set; } = 9;

    // Promemoria
    public bool RemindersEnabled { get; set; } = true;
    public bool ReminderPopup { get; set; } = true;
    public bool ReminderSound { get; set; } = true;
    public bool ReminderSystemNotification { get; set; } = true;
    public int SnoozeMinutes { get; set; } = 10;
    /// <summary>Ore all'indietro in cui recuperare i promemoria scattati mentre l'app era chiusa (0 = mai).</summary>
    public int CatchUpHours { get; set; } = 12;

    private static CalendarSettings? _current;

    /// <summary>Impostazioni in uso (caricate una volta, aggiornate da <see cref="Apply"/>).</summary>
    public static CalendarSettings Current => _current ??= Load();

    /// <summary>Rende attive e salva le nuove impostazioni.</summary>
    public static void Apply(CalendarSettings s) { s.Normalize(); _current = s; s.Save(); Saved?.Invoke(); }

    public static event Action? Saved;

    public static CalendarSettings Load()
    {
        try
        {
            if (File.Exists(CalendarPaths.SettingsFile))
                return Normalize(JsonSerializer.Deserialize<CalendarSettings>(File.ReadAllText(CalendarPaths.SettingsFile), CalendarJson.Options) ?? new());
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new();
    }

    public CalendarSettings Normalize()
    {
        FirstDay = FirstDay is >= 0 and <= 6 ? FirstDay : -1;
        ClockMode = Math.Clamp(ClockMode, 0, 2);
        DefaultView = Math.Clamp(DefaultView, 0, 2);
        DayStartHour = Math.Clamp(DayStartHour, 0, 22);
        DayEndHour = Math.Clamp(DayEndHour, DayStartHour + 1, 24);
        SlotMinutes = SlotMinutes is 15 or 30 or 60 ? SlotMinutes : 30;
        SnapMinutes = SnapMinutes is 5 or 10 or 15 or 30 ? SnapMinutes : 15;
        HourHeight = Math.Clamp(HourHeight, 32, 140);
        TaskPanelWidth = Math.Clamp(TaskPanelWidth, 260, 560);
        DefaultDurationMinutes = Math.Clamp(DefaultDurationMinutes, 5, 1440);
        DefaultTaskHour = Math.Clamp(DefaultTaskHour, 0, 23);
        SnoozeMinutes = Math.Clamp(SnoozeMinutes, 1, 1440);
        CatchUpHours = Math.Clamp(CatchUpHours, 0, 168);
        DefaultReminders ??= [];
        if (string.IsNullOrWhiteSpace(DefaultColor)) DefaultColor = "#9C7434";
        User = CalendarPaths.UserName;
        return this;
    }

    private static CalendarSettings Normalize(CalendarSettings s) => s.Normalize();

    public void Save()
    {
        Normalize();
        try
        {
            Directory.CreateDirectory(CalendarPaths.Dir);
            CalendarStore.WriteAtomic(CalendarPaths.SettingsFile, JsonSerializer.Serialize(this, CalendarJson.Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Primo giorno della settimana effettivo.</summary>
    public DayOfWeek EffectiveFirstDay =>
        FirstDay >= 0 ? (DayOfWeek)FirstDay : Loc.Instance.Culture.DateTimeFormat.FirstDayOfWeek;
}
