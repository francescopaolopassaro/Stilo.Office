namespace Stilo.Office.Core;

/// <summary>Stato della configurazione guidata iniziale (mostrata al primo avvio, richiamabile dalle Impostazioni).</summary>
public static class OfficeSetup
{
    private static string Marker => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StiloOffice", "setup.done");

    public static bool IsDone
    {
        get { try { return File.Exists(Marker); } catch { return true; } }
    }

    public static void MarkDone()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Marker)!);
            File.WriteAllText(Marker, DateTime.UtcNow.ToString("o"));
        }
        catch { /* non critico */ }
    }
}
