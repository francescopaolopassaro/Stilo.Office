using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Stilo.Office.App.Mcp;

/// <summary>Categoria di rischio di uno strumento MCP.</summary>
public enum McpCategory { Read, Write, Delete, System }

/// <summary>Cosa fare quando uno strumento di una categoria viene chiamato.</summary>
public enum McpPolicy { Off, Ask, Allow }

/// <summary>Una chiamata registrata nel registro.</summary>
public sealed record McpAuditEntry(DateTime Time, string Tool, McpCategory Category, string Summary, string Outcome);

/// <summary>Impostazioni del server MCP, salvate in %LOCALAPPDATA%/StiloOffice.Data/mcp.json.</summary>
public sealed class McpSettings
{
    private static readonly string FilePath = Stilo.Office.Core.AppData.File("mcp.json");
    private static readonly string AuditPath = Stilo.Office.Core.AppData.File("mcp-audit.log");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static McpSettings Instance { get; } = Load();

    /// <summary>Il server parte con l'app (predefinito: spento).</summary>
    public bool Enabled { get; set; }
    /// <summary>La procedura guidata di verifica (porta/firewall) è stata completata: senza, il server non parte mai.</summary>
    public bool WizardDone { get; set; }
    public int Port { get; set; } = 8765;
    /// <summary>Token Bearer richiesto ai client. Generato al primo uso, rigenerabile dalle Impostazioni.</summary>
    public string Token { get; set; } = NewToken();
    public Dictionary<McpCategory, McpPolicy> Policies { get; set; } = new()
    {
        [McpCategory.Read] = McpPolicy.Allow, [McpCategory.Write] = McpPolicy.Ask, [McpCategory.Delete] = McpPolicy.Ask, [McpCategory.System] = McpPolicy.Ask,
    };
    /// <summary>Cartelle in cui l'IA può leggere/scrivere file. Vuoto = nessun accesso ai file.</summary>
    public List<string> AllowedFolders { get; set; } =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
    ];
    /// <summary>Strumenti disattivati singolarmente (non compaiono nell'elenco e non si possono chiamare).</summary>
    public HashSet<string> DisabledTools { get; set; } = [];

    [JsonIgnore] public ObservableCollection<McpAuditEntry> Audit { get; } = new();
    /// <summary>Strumenti consentiti "sempre" per questa esecuzione dell'app dopo una conferma.</summary>
    [JsonIgnore] public HashSet<string> SessionAllowed { get; } = [];

    public event Action? Changed;

    public static string NewToken() => "so_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();

    public McpPolicy PolicyOf(McpCategory c) => Policies.TryGetValue(c, out var p) ? p : McpPolicy.Ask;

    /// <summary>File che l'utente ha allegato di sua mano alla chat dell'assistente: vale come consenso per quel file, in questa sessione.</summary>
    private static readonly HashSet<string> GrantedFiles = new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    public static void GrantFile(string path) { lock (GrantedFiles) GrantedFiles.Add(Path.GetFullPath(path)); }

    /// <param name="readOnly">Lo strumento chiamato solo legge: allora vale anche il consenso ai file allegati dall'utente (mai per scrivere o cancellare).</param>
    public bool IsPathAllowed(string path, bool readOnly = false)
    {
        try
        {
            var full = Path.GetFullPath(path);
            if (readOnly) lock (GrantedFiles) if (GrantedFiles.Contains(full)) return true;
            foreach (var f in AllowedFolders)
            {
                if (string.IsNullOrWhiteSpace(f)) continue;
                var root = Path.GetFullPath(f).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (full.StartsWith(root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return true;
            }
        }
        catch { }
        return false;
    }

    public void Save()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!); File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json)); }
        catch (Exception ex) { Console.Error.WriteLine("[Stilo.Office] mcp.json non salvato: " + ex.Message); }
        Changed?.Invoke();
    }

    private static McpSettings Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<McpSettings>(File.ReadAllText(FilePath), Json) ?? new McpSettings(); }
        catch (Exception ex) { Console.Error.WriteLine("[Stilo.Office] mcp.json illeggibile, uso i predefiniti: " + ex.Message); }
        var s = new McpSettings(); s.Save(); return s;
    }

    public void Log(McpAuditEntry e)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { Audit.Insert(0, e); while (Audit.Count > 200) Audit.RemoveAt(Audit.Count - 1); });
        try { File.AppendAllText(AuditPath, $"{e.Time:O}\t{e.Tool}\t{e.Category}\t{e.Outcome}\t{e.Summary.Replace('\n', ' ')}{Environment.NewLine}"); } catch { }
    }
}
