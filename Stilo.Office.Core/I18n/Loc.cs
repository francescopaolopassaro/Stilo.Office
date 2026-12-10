using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using PklNet.Core;

namespace Stilo.Office.Core;

/// <summary>Una lingua disponibile (file <c>locales/&lt;code&gt;.pkl</c>).</summary>
public sealed record LocLanguage(string Code, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// Gestione i18n di Stilo Office. I testi vivono in file Pkl (cartella <c>locales</c>, schema <c>Locale.pkl</c>):
/// <list type="bullet">
/// <item>se la CLI <c>pkl</c> è disponibile (PATH o <c>PKL_EXEC</c>) i file sono valutati da PklNet.Core
/// (con la validazione dei tipi di Pkl);</item>
/// <item>altrimenti un lettore integrato legge lo stesso formato (voci <c>["chiave"] = "testo"</c>),
/// così l'app funziona anche sul PC dell'utente senza installare Pkl.</item>
/// </list>
/// È la <b>sola fonte della lingua</b>: la shell Avalonia (binding all'indicizzatore), le pagine Blazor e i
/// componenti Stilo (che ricevono <see cref="Code"/>) la seguono tutte da qui.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public const string DefaultLanguage = "it";
    public const string FallbackLanguage = "en";

    private static readonly Regex EntryRx = new("^\\s*\\[\"(?<k>(?:[^\"\\\\]|\\\\.)+)\"\\]\\s*=\\s*\"(?<v>(?:[^\"\\\\]|\\\\.)*)\"\\s*$", RegexOptions.Compiled);
    private static readonly Regex PropRx = new("^\\s*(?<k>code|name)\\s*=\\s*\"(?<v>(?:[^\"\\\\]|\\\\.)*)\"\\s*$", RegexOptions.Compiled);

    private Dictionary<string, string> _current = new();
    private Dictionary<string, string> _fallback = new();
    private string _code = DefaultLanguage;

    public static Loc Instance { get; } = new();

    private Loc() { }

    /// <summary>Cartella dei file di lingua (accanto all'eseguibile).</summary>
    public static string LocalesDir => Path.Combine(AppContext.BaseDirectory, "locales");

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StiloOffice", "lingua.txt");

    /// <summary>Codice della lingua attiva (it, en, fr, de, es, pt).</summary>
    public string Code => _code;

    /// <summary>CultureInfo della lingua attiva (per i componenti che la richiedono).</summary>
    public CultureInfo Culture => CultureInfo.GetCultureInfo(_code);

    /// <summary>True se i testi sono stati valutati da PklNet (CLI pkl presente), false con il lettore integrato.</summary>
    public bool UsesPklEngine { get; private set; }

    /// <summary>Lingue disponibili (lette dai file, senza valutarli uno a uno).</summary>
    public IReadOnlyList<LocLanguage> Languages { get; private set; } = [];

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>La lingua è cambiata (thread chiamante: marshalling a cura di chi ascolta).</summary>
    public event Action? Changed;

    /// <summary>Testo per chiave (lingua attiva → inglese → chiave stessa). Usato dai binding Avalonia: <c>[chiave]</c>.</summary>
    public string this[string key] =>
        _current.TryGetValue(key, out var v) ? v :
        _fallback.TryGetValue(key, out v) ? v : key;

    /// <summary>Testo con segnaposto {0}, {1}…</summary>
    public static string T(string key, params object?[] args)
    {
        var s = Instance[key];
        return args.Length == 0 ? s : string.Format(CultureInfo.CurrentCulture, s, args);
    }

    /// <summary>Avvio: lingua salvata → lingua di sistema (se disponibile) → italiano.</summary>
    public void Initialize()
    {
        Languages = ScanLanguages();
        _fallback = Load(FallbackLanguage, out _) ?? new();

        var wanted = ReadSaved() ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        if (Languages.All(l => l.Code != wanted)) wanted = Languages.Any(l => l.Code == DefaultLanguage) ? DefaultLanguage : FallbackLanguage;
        Apply(wanted, persist: false);
    }

    /// <summary>Cambia lingua ovunque (shell, pagine Blazor, componenti) e la ricorda.</summary>
    public void SetLanguage(string code)
    {
        if (string.Equals(code, _code, StringComparison.OrdinalIgnoreCase)) return;
        if (Languages.All(l => l.Code != code)) return;
        Apply(code, persist: true);
    }

    private void Apply(string code, bool persist)
    {
        _current = Load(code, out var pkl) ?? new();
        UsesPklEngine = pkl;
        _code = code;
        try { CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = Culture; } catch { /* cultura non installata */ }
        if (persist) Save(code);

        UiThread.Post(() =>
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Code)));
        });
        Changed?.Invoke();
    }

    // ── Caricamento ───────────────────────────────────────────────────────────────

    private static IReadOnlyList<LocLanguage> ScanLanguages()
    {
        var list = new List<LocLanguage>();
        if (!Directory.Exists(LocalesDir)) return list;
        foreach (var file in Directory.EnumerateFiles(LocalesDir, "*.pkl").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var code = Path.GetFileNameWithoutExtension(file);
            if (code.Equals("Locale", StringComparison.OrdinalIgnoreCase)) continue;
            ParseLite(file, out var name);
            list.Add(new LocLanguage(code, name ?? code));
        }
        return list;
    }

    private static Dictionary<string, string>? Load(string code, out bool viaPkl)
    {
        viaPkl = false;
        var file = Path.Combine(LocalesDir, code + ".pkl");
        if (!File.Exists(file)) return null;

        if (PklAvailable())
        {
            try
            {
                var map = EvaluateWithPkl(file);
                if (map.Count > 0) { viaPkl = true; return map; }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[Stilo.Office] i18n: valutazione Pkl fallita, uso il lettore integrato: " + ex.Message);
            }
        }
        return ParseLite(file, out _);
    }

    private static bool PklAvailable()
    {
        if (Environment.GetEnvironmentVariable("STILO_I18N_PKL") == "0") return false;
        var exec = Environment.GetEnvironmentVariable("PKL_EXEC");
        if (!string.IsNullOrWhiteSpace(exec) && File.Exists(exec)) return true;

        var names = OperatingSystem.IsWindows() ? new[] { "pkl.exe", "pkl.bat", "pkl.cmd" } : new[] { "pkl" };
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            foreach (var n in names)
                try { if (File.Exists(Path.Combine(dir.Trim('"'), n))) return true; } catch { }
        return false;
    }

    /// <summary>Valutazione con PklNet.Core: il modulo (amends Locale.pkl) diventa un dizionario.</summary>
    private static Dictionary<string, string> EvaluateWithPkl(string file)
    {
        var root = Pkl.Load<Dictionary<string, object?>>(file) ?? throw new InvalidOperationException("Modulo Pkl vuoto");
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (root.TryGetValue("strings", out var strings) && strings is IDictionary dict)
            foreach (DictionaryEntry e in dict)
                if (e.Key?.ToString() is { } k && e.Value?.ToString() is { } v) result[k] = v;
        return result;
    }

    /// <summary>Lettore integrato per il sottoinsieme di Pkl usato dai file di lingua.</summary>
    private static Dictionary<string, string> ParseLite(string file, out string? name)
    {
        name = null;
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in File.ReadLines(file))
        {
            var t = line.TrimStart();
            if (t.Length == 0 || t.StartsWith("//")) continue;

            var m = EntryRx.Match(line);
            if (m.Success) { map[Unescape(m.Groups["k"].Value)] = Unescape(m.Groups["v"].Value); continue; }

            m = PropRx.Match(line);
            if (m.Success && m.Groups["k"].Value == "name") name = Unescape(m.Groups["v"].Value);
        }
        return map;
    }

    private static string Unescape(string s)
    {
        if (!s.Contains('\\')) return s;
        var sb = new System.Text.StringBuilder(s.Length);
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] != '\\' || i + 1 >= s.Length) { sb.Append(s[i]); continue; }
            var n = s[++i];
            sb.Append(n switch { 'n' => '\n', 't' => '\t', 'r' => '\r', _ => n });
        }
        return sb.ToString();
    }

    private static string? ReadSaved()
    {
        try { return File.Exists(SettingsPath) ? File.ReadAllText(SettingsPath).Trim() : null; }
        catch { return null; }
    }

    private static void Save(string code)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, code);
        }
        catch { /* preferenza non critica */ }
    }
}
