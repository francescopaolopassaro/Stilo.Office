namespace Stilo.Office.Core;

/// <summary>
/// Cartella dei dati dell'utente (impostazioni, recenti, lingua, token MCP): sta FUORI dalla cartella di
/// installazione (<c>%LOCALAPPDATA%\StiloOffice</c> è la radice di Velopack e viene ripulita a ogni setup/aggiornamento).
/// </summary>
public static class AppData
{
    private static readonly string Legacy = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StiloOffice");

    /// <summary>%LOCALAPPDATA%\StiloOffice.Data (equivalente sugli altri sistemi).</summary>
    public static string Dir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StiloOffice.Data");

    /// <summary>Percorso di un file di dati; se esiste solo nella vecchia posizione lo copia (migrazione una tantum).</summary>
    public static string File(string name)
    {
        var path = Path.Combine(Dir, name);
        try
        {
            Directory.CreateDirectory(Dir);
            var old = Path.Combine(Legacy, name);
            if (!System.IO.File.Exists(path) && System.IO.File.Exists(old)) System.IO.File.Copy(old, path);
        }
        catch { /* percorso comunque valido: il chiamante gestisce lettura/scrittura */ }
        return path;
    }
}
