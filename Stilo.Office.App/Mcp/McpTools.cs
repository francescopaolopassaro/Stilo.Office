using System.ComponentModel;
using Avalonia.Threading;
using ModelContextProtocol;
using Stilo.Documents.Images;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;
using Stilo.Office.Images.IO;

namespace Stilo.Office.App.Mcp;

/// <summary>Categoria di permesso dello strumento (letta dal filtro di autorizzazione).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class McpPermAttribute(McpCategory category, bool usesPath = false) : Attribute
{
    public McpCategory Category { get; } = category;
    /// <summary>Lo strumento riceve un percorso di file: va controllato contro le cartelle consentite.</summary>
    public bool UsesPath { get; } = usesPath;
}

internal static class Ui
{
    public static Task<T> Run<T>(Func<T> f) => Dispatcher.UIThread.InvokeAsync(f).GetTask();
    public static Task Run(Action a) => Dispatcher.UIThread.InvokeAsync(a).GetTask();
}

/// <summary>Strumenti per gestire l'app: documenti aperti di qualunque modulo.</summary>
[McpServerToolType]
public static class AppTools
{
    private static string Module(OfficeModule m) => m.ToString().ToLowerInvariant();

    internal static OfficeSession Find(string id) =>
        string.IsNullOrWhiteSpace(id) ? throw new McpException("Serve l'id del documento (list_documents).") :
        OfficeShellState.Instance.Sessions.FirstOrDefault(s => s.Id.ToString().StartsWith(id, StringComparison.OrdinalIgnoreCase))
        ?? throw new McpException($"Nessun documento con id '{id}'. Usa list_documents.");

    [McpServerTool(Name = "list_documents", Title = "Documenti aperti", ReadOnly = true), McpPerm(McpCategory.Read)]
    [Description("Elenca i documenti aperti in Stilo Office (tutti i moduli: Writer, Calc, Presentazioni, Pdf, Diagrammi, Immagini).")]
    public static Task<object> ListDocuments() => Ui.Run<object>(() => OfficeShellState.Instance.Sessions.Select(s => new
    {
        id = s.Id.ToString("N")[..8], module = Module(s.Module), title = s.Title, path = s.Path, modified = s.IsDirty, active = s.IsSelected,
    }).ToList());

    [McpServerTool(Name = "open_document", Title = "Apri documento", Destructive = false), McpPerm(McpCategory.Write, usesPath: true)]
    [Description("Apre un file in Stilo Office nel modulo adatto all'estensione (.docx, .xlsx, .pptx, .pdf, .png, .sip…) e restituisce l'id del documento.")]
    public static Task<object> OpenDocument([Description("Percorso assoluto del file")] string path) => Ui.Run<object>(() =>
    {
        if (!File.Exists(path)) throw new McpException("File non trovato: " + path);
        if (!FileFormats.IsSupported(path)) throw new McpException("Formato non supportato: " + Path.GetExtension(path));
        var st = OfficeShellState.Instance;
        var s = st.FindByPath(path) ?? st.NewSession(FileFormats.ModuleOf(path), path);
        st.Activate(s);
        return new { id = s.Id.ToString("N")[..8], module = Module(s.Module), title = s.Title };
    });

    [McpServerTool(Name = "activate_document", Title = "Porta in primo piano", ReadOnly = false, Idempotent = true), McpPerm(McpCategory.System)]
    [Description("Rende attivo (visibile) un documento aperto.")]
    public static Task<string> Activate([Description("Id da list_documents")] string id) => Ui.Run(() => { var s = Find(id); OfficeShellState.Instance.Activate(s); return "ok"; });

    [McpServerTool(Name = "close_document", Title = "Chiudi documento", Destructive = true), McpPerm(McpCategory.Delete)]
    [Description("Chiude un documento aperto. Le modifiche non salvate vanno perse.")]
    public static Task<string> Close([Description("Id da list_documents")] string id) => Ui.Run(() => { var s = Find(id); OfficeShellState.Instance.Close(s); return "chiuso"; });

    [McpServerTool(Name = "app_info", Title = "Informazioni sull'app", ReadOnly = true), McpPerm(McpCategory.Read)]
    [Description("Versione dell'app, lingua e moduli disponibili.")]
    public static object AppInfoTool() => new { name = "Stilo Office", version = AppInfo.Version, language = Loc.Instance.Code, modules = new[] { "writer", "calc", "presentations", "pdf", "diagrams", "images" } };
}

/// <summary>Strumenti del modulo Immagini: tutto passa dal motore Stilo.Office.Images, sul documento aperto nell'editor.</summary>
[McpServerToolType]
public static class ImageTools
{
    private static ImageDoc Doc(string id)
    {
        var s = AppTools.Find(id);
        if (s.Module != OfficeModule.Images) throw new McpException("Il documento non è un'immagine.");
        if (s.Document is not ImageDoc d) { d = s.Path is { } p ? ImageIO.Load(p) : new ImageDoc(1280, 720, transparent: false); s.Document = d; }
        return d;
    }

    private static void Touch(string id) => AppTools.Find(id).IsDirty = true;

    private static T Edit<T>(string id, Func<ImageDoc, T> f) => f(Doc(id));

    [McpServerTool(Name = "image_new", Title = "Nuova immagine"), McpPerm(McpCategory.Write)]
    [Description("Crea una nuova immagine e la apre nell'editor. Restituisce l'id.")]
    public static Task<object> New(int width, int height, [Description("Sfondo trasparente (altrimenti bianco)")] bool transparent = false) => Ui.Run<object>(() =>
    {
        if (width is < 1 or > 16000 || height is < 1 or > 16000) throw new McpException("Dimensioni valide: 1–16000 px.");
        var st = OfficeShellState.Instance; var s = st.NewSession(OfficeModule.Images);
        s.Document = new ImageDoc(width, height, transparent); s.IsDirty = true;
        return new { id = s.Id.ToString("N")[..8], width, height };
    });

    [McpServerTool(Name = "image_info", Title = "Informazioni sull'immagine", ReadOnly = true), McpPerm(McpCategory.Read)]
    [Description("Dimensioni, livelli, selezione e cronologia di un'immagine aperta.")]
    public static Task<object> Info(string id) => Ui.Run<object>(() => Edit<object>(id, d => new
    {
        width = d.Width, height = d.Height, activeLayer = d.ActiveIndex, hasSelection = d.HasSelection, canUndo = d.CanUndo, canRedo = d.CanRedo,
        layers = d.Layers.Select((l, i) => new { index = i, name = l.Name, visible = l.Visible, opacity = l.Opacity, blend = l.Mode.ToString(), group = l.IsGroup, adjustment = l.IsAdjustment, depth = l.Depth }).ToList(),
    }));

    [McpServerTool(Name = "image_get", Title = "Vedi l'immagine", ReadOnly = true), McpPerm(McpCategory.Read)]
    [Description("Restituisce l'immagine composta (tutti i livelli visibili) come PNG, ridotta a maxSize pixel sul lato lungo.")]
    public static async Task<CallToolResult> Get(string id, [Description("Lato lungo massimo, 64–2048")] int maxSize = 1024)
    {
        var (png, w, h) = await Ui.Run(() => Edit(id, d =>
        {
            var rgba = d.Flatten(); int w = d.Width, h = d.Height; maxSize = Math.Clamp(maxSize, 64, 2048);
            var k = Math.Min(1.0, (double)maxSize / Math.Max(w, h));
            if (k < 1) { var nw = Math.Max(1, (int)(w * k)); var nh = Math.Max(1, (int)(h * k)); rgba = Resampler.Resize(rgba, w, h, nw, nh, ResampleMode.Bicubic); w = nw; h = nh; }
            using var ms = new MemoryStream(); new RasterImage(w, h, rgba).Save(ms, RasterFormat.Png); return (ms.ToArray(), w, h);
        }));
        return new CallToolResult { Content = [ImageContentBlock.FromBytes(png, "image/png"), new TextContentBlock { Text = $"{w}×{h} px" }] };
    }

    [McpServerTool(Name = "image_save", Title = "Salva immagine"), McpPerm(McpCategory.Write, usesPath: true)]
    [Description("Salva l'immagine in un file (.png .jpg .bmp .gif .ico .tif .psd .sip). Senza percorso usa quello del documento.")]
    public static Task<string> Save(string id, [Description("Percorso assoluto di destinazione")] string? path = null) => Ui.Run(() =>
    {
        var s = AppTools.Find(id); var d = Doc(id); var target = path ?? s.Path ?? throw new McpException("Serve un percorso.");
        if (!ImageIO.SaveExtensions.Contains(Path.GetExtension(target).ToLowerInvariant())) throw new McpException("Estensione non supportata: " + Path.GetExtension(target));
        ImageIO.Save(d, target); s.Path = target; s.IsDirty = false; return "salvato: " + target;
    });

    [McpServerTool(Name = "image_adjustments", Title = "Elenco regolazioni e filtri", ReadOnly = true), McpPerm(McpCategory.Read)]
    [Description("Elenco di regolazioni e filtri disponibili con i loro parametri (id, minimo, massimo, predefinito).")]
    public static object Adjustments() => AdjustOps.All.Select(o => new { id = o.Id, title = o.Title, group = o.Group.ToString(), parameters = o.Params.Select(p => new { key = p.Key, label = p.Label, min = p.Min, max = p.Max, @default = p.Default }).ToList() }).ToList();

    [McpServerTool(Name = "image_apply", Title = "Applica regolazione o filtro"), McpPerm(McpCategory.Write)]
    [Description("Applica una regolazione/filtro (id da image_adjustments) al livello attivo, rispettando selezione e maschera. values = valori dei parametri nell'ordine dell'elenco; se omessi, i predefiniti.")]
    public static Task<string> Apply(string id, string adjustment, double[]? values = null) => Ui.Run(() =>
    {
        var d = Doc(id); var op = AdjustOps.Find(adjustment) ?? throw new McpException("Regolazione sconosciuta: " + adjustment);
        var v = values is { Length: > 0 } ? values : op.Defaults();
        if (v.Length != op.Params.Length) throw new McpException($"Servono {op.Params.Length} valori.");
        if (d.Active.LockAll) throw new McpException("Il livello attivo è bloccato.");
        AdjustOps.Commit(d, (byte[])d.Active.Pixels.Clone(), op, v); Touch(id); return "ok";
    });

    [McpServerTool(Name = "image_resize", Title = "Ridimensiona"), McpPerm(McpCategory.Write)]
    [Description("Ridimensiona l'immagine (ricampionando tutti i livelli).")]
    public static Task<string> Resize(string id, int width, int height) => Ui.Run(() =>
    {
        if (width is < 1 or > 30000 || height is < 1 or > 30000) throw new McpException("Dimensioni valide: 1–30000 px.");
        Adjustments_.Resize(Doc(id), width, height); Touch(id); return "ok";
    });

    [McpServerTool(Name = "image_transform", Title = "Ruota o ribalta"), McpPerm(McpCategory.Write)]
    [Description("Ruota o ribalta: FlipHorizontal, FlipVertical, Rotate90, Rotate180, Rotate270.")]
    public static Task<string> Transform(string id, string kind) => Ui.Run(() =>
    {
        if (!Enum.TryParse<ImageTransform>(kind, true, out var k)) throw new McpException("Valori: " + string.Join(", ", Enum.GetNames<ImageTransform>()));
        Adjustments_.Transform(Doc(id), k); Touch(id); return "ok";
    });

    [McpServerTool(Name = "image_select", Title = "Selezione"), McpPerm(McpCategory.Write)]
    [Description("Seleziona: all (tutto), none (nessuna), invert, rect (x0,y0,x1,y1), wand (x,y,tolerance).")]
    public static Task<string> Select(string id, string mode, int x0 = 0, int y0 = 0, int x1 = 0, int y1 = 0, int tolerance = 24) => Ui.Run(() =>
    {
        var d = Doc(id);
        switch (mode.ToLowerInvariant())
        {
            case "all": d.SelectAll(); break;
            case "none": d.Deselect(); break;
            case "invert": d.InvertSelection(); break;
            case "rect": d.SelectRectangle(x0, y0, x1, y1, SelectionMode.Replace); break;
            case "wand": d.MagicWand(x0, y0, tolerance, true, false, SelectionMode.Replace); break;
            default: throw new McpException("Modi: all, none, invert, rect, wand.");
        }
        return d.HasSelection ? "selezione attiva" : "nessuna selezione";
    });

    [McpServerTool(Name = "image_crop", Title = "Ritaglia sulla selezione"), McpPerm(McpCategory.Write)]
    [Description("Ritaglia l'immagine sul riquadro della selezione attiva.")]
    public static Task<string> Crop(string id) => Ui.Run(() => { var d = Doc(id); if (!d.HasSelection) throw new McpException("Serve una selezione."); d.CropToSelection(); Touch(id); return "ok"; });

    [McpServerTool(Name = "image_fill", Title = "Riempi la selezione"), McpPerm(McpCategory.Write)]
    [Description("Riempie la selezione (o tutto il livello) con un colore esadecimale #RRGGBB.")]
    public static Task<string> Fill(string id, string color) => Ui.Run(() =>
    {
        var d = Doc(id); var c = Rgb(color); var had = d.HasSelection; if (!had) d.SelectAll(); d.FillSelection(c.r, c.g, c.b); if (!had) d.Deselect(); Touch(id); return "ok";
    });

    [McpServerTool(Name = "image_draw", Title = "Disegna"), McpPerm(McpCategory.Write)]
    [Description("Disegna con uno strumento sul livello attivo lungo una poligonale di punti [x,y,x,y,…]. tool: Brush, Pencil, Eraser, Line, Rectangle, Ellipse, Fill (usa il primo punto).")]
    public static Task<string> Draw(string id, string tool, double[] points, string color = "#000000", double size = 8, double hardness = 0.8, double opacity = 1) => Ui.Run(() =>
    {
        var d = Doc(id); if (!Enum.TryParse<ToolKind>(tool, true, out var kind) || kind is not (ToolKind.Brush or ToolKind.Pencil or ToolKind.Eraser or ToolKind.Line or ToolKind.Rectangle or ToolKind.Ellipse or ToolKind.Fill))
            throw new McpException("Strumenti: Brush, Pencil, Eraser, Line, Rectangle, Ellipse, Fill.");
        if (points.Length < 2 || points.Length % 2 != 0) throw new McpException("points = x,y,x,y,… (coppie).");
        if (d.Active.LockAll || d.Active.IsGroup) throw new McpException("Il livello attivo non è disegnabile.");
        var t = new ToolController(d) { Tool = kind, Color = Rgb(color), Size = Math.Clamp(size, 1, 500), Hardness = Math.Clamp(hardness, 0, 1), Opacity = Math.Clamp(opacity, 0, 1) };
        t.Down(points[0], points[1]);
        for (var i = 2; i + 1 < points.Length; i += 2) t.Move(points[i], points[i + 1]);
        t.Up(); Touch(id); return "ok";
    });

    [McpServerTool(Name = "image_layer", Title = "Livelli"), McpPerm(McpCategory.Write)]
    [Description("Gestisce i livelli. action: add, duplicate, select (index), set (index, name?, visible?, opacity? 0–1, blend?), move_up, move_down, group (indices, name).")]
    public static Task<object> Layer(string id, string action, int index = -1, string? name = null, bool? visible = null, double? opacity = null, string? blend = null, int[]? indices = null) => Ui.Run<object>(() =>
    {
        var d = Doc(id);
        Layer At(int i) => i >= 0 && i < d.Layers.Count ? d.Layers[i] : throw new McpException("Indice livello non valido.");
        switch (action.ToLowerInvariant())
        {
            case "add": d.AddLayer(); if (name is not null) d.RenameLayer(d.Active, name); break;
            case "duplicate": d.DuplicateLayer(); break;
            case "select": d.ActiveIndex = d.Layers.IndexOf(At(index)); break;
            case "set":
            {
                var l = At(index);
                if (name is not null) d.RenameLayer(l, name);
                if (visible is { } v) d.SetVisible(l, v);
                if (opacity is { } o) d.SetOpacity(l, Math.Clamp(o, 0, 1));
                if (blend is not null) d.SetBlendMode(l, Enum.TryParse<BlendMode>(blend, true, out var bm) ? bm : throw new McpException("Fusione sconosciuta: " + blend));
                break;
            }
            case "move_up": d.MoveLayer(1); break;
            case "move_down": d.MoveLayer(-1); break;
            case "group": d.GroupLayers((indices ?? []).Select(At), name ?? "Group"); break;
            default: throw new McpException("Azioni: add, duplicate, select, set, move_up, move_down, group.");
        }
        Touch(id); return new { layers = d.Layers.Count, active = d.ActiveIndex };
    });

    [McpServerTool(Name = "image_delete_layer", Title = "Elimina livello", Destructive = true), McpPerm(McpCategory.Delete)]
    [Description("Elimina il livello (o gruppo) all'indice dato.")]
    public static Task<string> DeleteLayer(string id, int index) => Ui.Run(() =>
    {
        var d = Doc(id); if (index < 0 || index >= d.Layers.Count) throw new McpException("Indice livello non valido.");
        if (d.Layers.Count <= 1) throw new McpException("Deve restare almeno un livello.");
        d.ActiveIndex = index; d.DeleteLayer(); Touch(id); return "ok";
    });

    [McpServerTool(Name = "image_undo", Title = "Annulla / ripeti"), McpPerm(McpCategory.Write)]
    [Description("Annulla (redo=false) o ripete (redo=true) l'ultima operazione.")]
    public static Task<string> Undo(string id, bool redo = false) => Ui.Run(() => { var d = Doc(id); if (redo) d.Redo(); else d.Undo(); return redo ? "ripetuto" : "annullato"; });

    private static (byte r, byte g, byte b) Rgb(string hex) => ColorMath.TryParseHex(hex, out var c) ? c : throw new McpException("Colore non valido (atteso #RRGGBB): " + hex);
}

// alias per evitare ambiguità con il metodo statico Adjustments() dello strumento
internal static class Adjustments_
{
    public static void Resize(ImageDoc d, int w, int h) => Stilo.Office.Images.Engine.Adjustments.Resize(d, w, h);
    public static void Transform(ImageDoc d, ImageTransform t) => Stilo.Office.Images.Engine.Adjustments.Transform(d, t);
}
