using System.Text.Json;

namespace Stilo.Office.Core;

/// <summary>
/// File recenti: elenco dei documenti aperti/salvati, persistito in JSON
/// (%LOCALAPPDATA%/StiloOffice/recenti.json). Condiviso tra chrome nativa (menu Stilo, home)
/// e aperture da riga di comando/associazioni; le notifiche passano per <see cref="UiThread"/>.
/// </summary>
public static class OfficeRecents
{
    private const int MaxItems = 12;
    private static readonly object Gate = new();

    /// <summary>File di persistenza (per utente, senza privilegi).</summary>
    public static string StorePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "StiloOffice", "recenti.json");

    /// <summary>Elenco corrente (il più recente per primo).</summary>
    public static IReadOnlyList<string> Items
    {
        get
        {
            lock (Gate) return Load();
        }
    }

    /// <summary>L'elenco è cambiato (aggiunto/rimosso/svuotato). Evento sul thread chiamante: va marshalled.</summary>
    public static event Action? Changed;

    /// <summary>Mette un percorso in testa all'elenco (idempotente, mai duplicati).</summary>
    public static void Add(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try { path = Path.GetFullPath(path); }
        catch { return; }

        lock (Gate)
        {
            var items = Load();
            items.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            items.Insert(0, path);
            if (items.Count > MaxItems) items.RemoveRange(MaxItems, items.Count - MaxItems);
            Save(items);
        }
        Raise();
    }

    public static void Remove(string path)
    {
        lock (Gate)
        {
            var items = Load();
            if (items.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)) == 0) return;
            Save(items);
        }
        Raise();
    }

    public static void Clear()
    {
        lock (Gate) Save(new List<string>());
        Raise();
    }

    /// <summary>Toglie i percorsi che non esistono più (chiamato dalla UI prima di mostrare l'elenco).</summary>
    public static void PruneMissing()
    {
        lock (Gate)
        {
            var items = Load();
            var alive = items.Where(File.Exists).ToList();
            if (alive.Count == items.Count) return;
            Save(alive);
        }
        Raise();
    }

    private static void Raise() => UiThread.Post(() => Changed?.Invoke());

    private static List<string> Load()
    {
        try
        {
            if (File.Exists(StorePath))
            {
                var json = File.ReadAllText(StorePath);
                return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
            }
        }
        catch { /* file corrotto: si ricomincia da vuoto */ }
        return new List<string>();
    }

    private static void Save(List<string> items)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
            File.WriteAllText(StorePath, JsonSerializer.Serialize(items, new JsonSerializerOptions
            {
                WriteIndented = true,
            }));
        }
        catch { /* errore di persistenza non bloccante */ }
    }
}
