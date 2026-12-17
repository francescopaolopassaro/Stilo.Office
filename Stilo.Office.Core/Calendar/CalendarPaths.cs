namespace Stilo.Office.Core.Calendar;

/// <summary>
/// Cartella dei dati del calendario, per sistema operativo e per utente corrente:
/// Windows <c>%LOCALAPPDATA%\StiloOffice.Data\Calendar\&lt;utente&gt;</c>,
/// macOS <c>~/Library/Application Support/StiloOffice.Data/Calendar/&lt;utente&gt;</c>,
/// Linux <c>$XDG_DATA_HOME</c> (o <c>~/.local/share</c>)<c>/StiloOffice.Data/Calendar/&lt;utente&gt;</c>.
/// </summary>
public static class CalendarPaths
{
    private static string? _dir;

    /// <summary>Nome dell'utente del sistema operativo, ripulito per l'uso come nome di cartella.</summary>
    public static string UserName
    {
        get
        {
            var n = Environment.UserName;
            if (string.IsNullOrWhiteSpace(n)) n = "default";
            foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
            return n;
        }
    }

    public static string Dir => _dir ??= Resolve();

    /// <summary>Solo per i test: sposta la cartella dei dati.</summary>
    public static void Override(string dir) => _dir = dir;

    private static string Resolve()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string root;
        if (OperatingSystem.IsWindows())
            root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        else if (OperatingSystem.IsMacOS())
            root = Path.Combine(home, "Library", "Application Support");
        else
            root = Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } x && Path.IsPathRooted(x)
                ? x : Path.Combine(home, ".local", "share");
        if (string.IsNullOrEmpty(root)) root = Path.GetTempPath();
        return Path.Combine(root, "StiloOffice.Data", "Calendar", UserName);
    }

    public static string MonthFile(int year, int month) => Path.Combine(Dir, $"{year:0000}-{month:00}.json");
    public static string SeriesFile => Path.Combine(Dir, "ricorrenti.json");
    public static string InboxFile => Path.Combine(Dir, "senza-data.json");
    public static string SettingsFile => Path.Combine(Dir, "impostazioni.json");
    public static string StateFile => Path.Combine(Dir, "promemoria-stato.json");
}
