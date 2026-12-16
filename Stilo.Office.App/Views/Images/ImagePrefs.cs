using System.Text.Json;
using Avalonia.Input;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views.Images;

/// <summary>Preferenze dell'editor di immagini, salvate in %LOCALAPPDATA%\StiloOffice.Data\immagini-preferenze.json.</summary>
public sealed class ImagePrefs
{
    public int UndoSteps { get; set; } = 40;
    public int RulerUnit { get; set; }
    public double GridSize { get; set; } = 32;
    public bool ShowRulers { get; set; }
    public bool ShowGrid { get; set; }
    public bool SnapToGuides { get; set; } = true;
    public int ExportQuality { get; set; } = 85;
    /// <summary>Lettera per ogni strumento (solo gli scostamenti dalle predefinite).</summary>
    public Dictionary<string, string> Shortcuts { get; set; } = [];

    /// <summary>Strumenti con la scorciatoia predefinita (id → lettera). L'id è anche la chiave <c>img.pref.tool.&lt;id&gt;</c>.</summary>
    public static readonly (string id, string key)[] ToolDefaults =
    [
        ("brush", "B"), ("pencil", "P"), ("eraser", "E"), ("clone", "S"), ("pen", "N"), ("heal", "J"), ("smudge", "F"), ("fill", "G"),
        ("picker", "I"), ("line", "L"), ("rect", "R"), ("ellipse", "O"), ("shape", "U"), ("pan", "H"), ("text", "T"), ("move", "V"),
        ("crop", "C"), ("wand", "W"), ("select", "M"), ("lasso", "Q"), ("polygon", "K"), ("gradient", "Y"), ("persp", "Z"), ("warp", "A"), ("puppet", ""),
    ];

    public const int MinUndo = 5, MaxUndo = 200;

    private static string FilePath => AppData.File("immagini-preferenze.json");
    private static ImagePrefs? _current;
    public static ImagePrefs Current => _current ??= Load();

    private static ImagePrefs Load()
    {
        try { if (File.Exists(FilePath)) return Normalize(JsonSerializer.Deserialize<ImagePrefs>(File.ReadAllText(FilePath)) ?? new()); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new();
    }

    private static ImagePrefs Normalize(ImagePrefs p)
    {
        p.UndoSteps = Math.Clamp(p.UndoSteps, MinUndo, MaxUndo); p.GridSize = Math.Clamp(p.GridSize, 2, 1000); p.RulerUnit = Math.Clamp(p.RulerUnit, 0, 2);
        p.ExportQuality = Math.Clamp(p.ExportQuality, 1, 100); p.Shortcuts ??= [];
        return p;
    }

    public void Save()
    {
        Normalize(this);
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Apply();
    }

    /// <summary>Porta nel motore i valori che valgono per tutti i documenti.</summary>
    public void Apply() => Stilo.Office.Images.Engine.ImageDoc.HistoryLimit = UndoSteps;

    public string KeyFor(string tool) => Shortcuts.TryGetValue(tool, out var k) && k.Length == 1 ? k.ToUpperInvariant() : ToolDefaults.First(t => t.id == tool).key;

    /// <summary>Tasto → strumento; se due strumenti hanno la stessa lettera vince il primo.</summary>
    public Dictionary<Key, string> KeyMap()
    {
        var map = new Dictionary<Key, string>();
        foreach (var (id, _) in ToolDefaults)
            if (Enum.TryParse<Key>(KeyFor(id), out var k) && !map.ContainsKey(k)) map[k] = id;
        return map;
    }

    /// <summary>Lettere riservate ad altre azioni (non assegnabili agli strumenti).</summary>
    public static readonly HashSet<string> Reserved = ["X", "D"];
}
