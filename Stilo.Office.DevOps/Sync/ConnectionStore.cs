using System.Text;
using System.Text.Json;

namespace Stilo.Office.DevOps.Sync;

/// <summary>A saved connection to an external service (name, kind of service, address and secret). Kept only inside the encrypted store.</summary>
public sealed class SavedConnection
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    /// <summary>Provider id, as in <see cref="Integrations"/> ("azuredevops", ...).</summary>
    public string Provider { get; set; } = "azuredevops";
    public string Url { get; set; } = "";
    public string Token { get; set; } = "";
    /// <summary>Anything else a provider needs (user name, tenant, default project, ...).</summary>
    public Dictionary<string, string> Extra { get; set; } = new();
}

/// <summary>
/// The connections of the user, all in one file that is encrypted as a whole (not only the tokens): names, addresses and secrets
/// are unreadable without the Windows account (DPAPI) or the key file of the user's data folder (see <see cref="SecretBox"/>).
/// </summary>
public sealed class ConnectionStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };
    private readonly string _path;
    private readonly List<SavedConnection> _items = new();

    public ConnectionStore(string path) { _path = path; Load(); }

    public IReadOnlyList<SavedConnection> All => _items;

    /// <summary>True when the file exists but cannot be decrypted here (another user, another computer, damaged): it is left untouched.</summary>
    public bool Unreadable { get; private set; }

    public SavedConnection? Find(string? id) => id == null ? null : _items.FirstOrDefault(c => c.Id == id);

    /// <summary>Adds the connection, or replaces the one with the same id. The file is rewritten at once.</summary>
    public void Save(SavedConnection c)
    {
        if (Unreadable) throw new InvalidOperationException("The saved connections cannot be read on this account, so they are not overwritten.");
        var i = _items.FindIndex(x => x.Id == c.Id);
        if (i >= 0) _items[i] = c; else _items.Add(c);
        Write();
    }

    public bool Remove(string id)
    {
        if (Unreadable) return false;
        var n = _items.RemoveAll(c => c.Id == id) > 0;
        if (n) Write();
        return n;
    }

    private void Load()
    {
        if (!File.Exists(_path)) return;
        try
        {
            var plain = SecretBox.Unprotect(File.ReadAllText(_path, Encoding.UTF8).Trim());
            if (plain == null) { Unreadable = true; return; }
            _items.AddRange(JsonSerializer.Deserialize<List<SavedConnection>>(plain, Json) ?? new());
        }
        catch { Unreadable = true; }
    }

    private void Write()
    {
        var dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var box = SecretBox.Protect(JsonSerializer.Serialize(_items, Json));
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, box, Encoding.UTF8);      // written aside and swapped in: a crash cannot leave a half file
        File.Move(tmp, _path, overwrite: true);
    }
}
