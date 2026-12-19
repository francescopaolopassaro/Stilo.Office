using System.ComponentModel;
using System.Text.Json;
using System.Text.RegularExpressions;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Stilo.Office.Blazor.Documents;
using Stilo.Office.Core;

namespace Stilo.Office.App.Mcp;

/// <summary>Strumenti del modulo Writer: creano documenti dai modelli, ne leggono il testo e li salvano (docx, pdf, html, md).</summary>
[McpServerToolType]
public static partial class WriterTools
{
    /// <summary>Esegue sul thread dell'interfaccia e, se qualcosa va storto, restituisce il motivo vero invece dell'errore generico.</summary>
    private static Task<T> Safe<T>(Func<T> f) => Ui.Run<T>(() =>
    {
        try { return f(); }
        catch (McpException) { throw; }
        catch (Exception ex) { throw new McpException(ex.GetType().Name + ": " + ex.Message); }
    });
    // ── Lettura tollerante dei dati: chiavi in qualunque maiuscola, numeri anche come testo, liste anche come testo unico ──

    private static JsonElement? Prop(JsonElement o, params string[] names)
    {
        if (o.ValueKind != JsonValueKind.Object) return null;
        foreach (var p in o.EnumerateObject())
            if (names.Any(n => string.Equals(n, p.Name, StringComparison.OrdinalIgnoreCase))) return p.Value;
        return null;
    }

    private static string Text(JsonElement? e) => e is null ? "" : e.Value.ValueKind switch
    {
        JsonValueKind.String => e.Value.GetString() ?? "", JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => e.Value.ToString(),
        JsonValueKind.Array => string.Join(", ", e.Value.EnumerateArray().Select(x => Text(x))), _ => "",
    };

    private static string Pick(JsonElement o, params string[] names) => Text(Prop(o, names));

    private static IEnumerable<JsonElement> Items(JsonElement? e)
    {
        if (e is null) yield break;
        var v = e.Value;
        if (v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } raw)
        {
            JsonDocument? doc = null;
            try { doc = JsonDocument.Parse(raw); } catch (JsonException) { }   // il modello a volte manda la lista come testo JSON
            if (doc is not null) { foreach (var x in Items(doc.RootElement.Clone())) yield return x; doc.Dispose(); yield break; }
            foreach (var line in raw.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) yield return JsonSerializer.SerializeToElement(line);
            yield break;
        }
        if (v.ValueKind == JsonValueKind.Array) { foreach (var x in v.EnumerateArray()) yield return x; }
        else if (v.ValueKind == JsonValueKind.Object) yield return v;
    }

    private static string[] Strings(JsonElement? e) => Items(e).Select(x => Text(x)).Where(s => s.Length > 0).ToArray();

    private static CvSkill[] Skills(JsonElement? e) => Items(e).Select(x => x.ValueKind == JsonValueKind.Object
        ? new CvSkill(Pick(x, "name", "skill", "nome"), int.TryParse(Pick(x, "level", "livello", "rating"), out var l) ? l : 3)
        : new CvSkill(Text(x), 3)).Where(s => s.Name.Length > 0).ToArray();

    private static CvEducation[] Education(JsonElement? e) => Items(e).Select(x => x.ValueKind == JsonValueKind.Object
        ? new CvEducation(Pick(x, "title", "degree", "titolo"), Pick(x, "school", "institution", "scuola", "istituto"), Pick(x, "when", "period", "years", "periodo", "anni"))
        : new CvEducation(Text(x), "", "")).Where(s => s.Title.Length > 0).ToArray();

    private static CvJob[] Jobs(JsonElement? e) => Items(e).Where(x => x.ValueKind == JsonValueKind.Object).Select(x => new CvJob(
        Pick(x, "role", "title", "ruolo", "position"), Pick(x, "company", "employer", "azienda"), Pick(x, "when", "period", "years", "periodo", "anni"),
        Strings(Prop(x, "bullets", "points", "highlights", "punti", "description", "descrizione")))).Where(j => j.Role.Length > 0).ToArray();
    /// <summary>Lavoro su file (conversioni anche asincrone): MAI sul thread dell'interfaccia, dove aspettarle la bloccherebbe.</summary>
    private static Task<T> Bg<T>(Func<T> f) => Task.Run(() =>
    {
        try { return f(); }
        catch (McpException) { throw; }
        catch (Exception ex) { throw new McpException(ex.GetType().Name + ": " + ex.Message); }
    });

    private static WriterDoc Doc(OfficeSession s) =>
        s.Module == OfficeModule.Writer && s.Document is WriterDoc d ? d : throw new McpException("Il documento non è di Writer.");

    [McpServerTool(Name = "writer_create_cv", Title = "Crea curriculum dal modello"), McpPerm(McpCategory.Write)]
    [Description("Crea in Writer un curriculum con il modello di Stilo (intestazione blu, colonna crema, dettagli oro) a partire dai dati e lo apre. Restituisce l'id del documento; poi usa writer_save per salvarlo in .docx o .pdf. Compila solo le sezioni di cui hai i dati: quelle vuote non compaiono. Livelli delle competenze da 0 a 5.")]
    public static Task<object> CreateCv(
        [Description("Nome e cognome")] string name,
        [Description("Qualifica o ruolo, sotto il nome")] string headline,
        [Description("Righe di contatto: email, telefono, città, sito, profilo (lista di testi)")] JsonElement? contacts = null,
        [Description("Breve presentazione")] string? profile = null,
        [Description("Competenze: lista di oggetti {name, level 0-5}")] JsonElement? skills = null,
        [Description("Lingue, es. Inglese — fluente (lista di testi)")] JsonElement? languages = null,
        [Description("Titoli di studio: lista di oggetti {title, school, when}")] JsonElement? education = null,
        [Description("Esperienze, dalla più recente: lista di oggetti {role, company, when, bullets: lista di testi}")] JsonElement? jobs = null,
        [Description("Altro (premi, pubblicazioni, interessi), testo semplice")] string? extra = null,
        [Description("Lingua dei titoli di sezione: it, en, fr, de, es, pt")] string language = "it") => Safe<object>(() =>
    {
        var data = new CvData(name, headline, Strings(contacts), profile ?? "", Skills(skills), Strings(languages), Education(education), Jobs(jobs),
            System.Net.WebUtility.HtmlEncode(extra ?? ""), CvLabels.For(language));
        var html = TemplateFactory.BuildCv(data);
        var st = OfficeShellState.Instance;
        var s = st.NewSession(OfficeModule.Writer, null, "CV " + name, new WriterDoc { Html = html, Loaded = true });
        s.IsDirty = true; st.Activate(s);
        return new { id = s.Id.ToString("N")[..8], title = s.Title };
    });

    [McpServerTool(Name = "writer_create_document", Title = "Crea documento da HTML"), McpPerm(McpCategory.Write)]
    [Description("Crea in Writer un documento nuovo con il contenuto HTML dato (paragrafi, titoli, elenchi, tabelle) e lo apre. Restituisce l'id.")]
    public static Task<object> CreateDocument([Description("Titolo del documento")] string title, [Description("Contenuto in HTML")] string html) => Safe<object>(() =>
    {
        var st = OfficeShellState.Instance;
        var s = st.NewSession(OfficeModule.Writer, null, title, new WriterDoc { Html = html, Loaded = true });
        s.IsDirty = true; st.Activate(s);
        return new { id = s.Id.ToString("N")[..8], title = s.Title };
    });

    [McpServerTool(Name = "writer_read", Title = "Leggi il testo di un documento", ReadOnly = true), McpPerm(McpCategory.Read)]
    [Description("Restituisce il testo (senza formattazione) di un documento Writer aperto.")]
    public static Task<string> Read([Description("Id da list_documents")] string id) => Safe(() =>
    {
        var html = Doc(AppTools.Find(id)).Html;
        var text = Regex.Replace(html, @"<(br|/p|/h\d|/li|/tr)\s*/?>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "<[^>]+>", " ");
        text = System.Net.WebUtility.HtmlDecode(text);
        return Regex.Replace(Regex.Replace(text, @"[ \t]+", " "), @"\n\s*\n+", "\n").Trim();
    });


    private const int MaxText = 60000;

    [McpServerTool(Name = "file_read_text", Title = "Leggi il testo di un file", ReadOnly = true), McpPerm(McpCategory.Read, usesPath: true)]
    [Description("Estrae il testo da un file di qualunque formato di Stilo Office: .docx .dotx .pdf .html .md .txt (testo), .xlsx .xlsm .xltx .csv .tsv (celle, foglio per foglio), .pptx .potx (testo delle diapositive), .mmd .mermaid .sdi (diagrammi), .sprj (progetto). Per le immagini restituisce solo il tipo: usa gli strumenti image_*.")]
    public static Task<string> ReadFileText([Description("Percorso assoluto del file")] string path) => Bg(() =>
    {
        if (!File.Exists(path)) throw new McpException("File non trovato: " + path);
        var ext = FileFormats.ExtensionOf(path);
        string text = ext switch
        {
            ".docx" or ".dotx" or ".pdf" or ".html" or ".htm" or ".md" or ".markdown" => HtmlToText(DocumentIO.ReadAsHtml(path)),
            ".xlsx" or ".xlsm" or ".xltx" => OoxmlText.Workbook(path),
            ".pptx" or ".potx" => OoxmlText.Slides(path),
            ".csv" or ".tsv" or ".txt" or ".mmd" or ".mermaid" or ".sdi" or ".sprj" => File.ReadAllText(path),
            _ when FileFormats.ImageExtensions.Contains(ext) => "(immagine " + ext + ": apri con open_document e usa gli strumenti image_*)",
            _ when FileFormats.IsSupported(path) => "(formato " + ext + ": apri con open_document)",
            _ => File.ReadAllText(path),
        };
        return text.Length > MaxText ? text[..MaxText] + "\n…(troncato)" : text;
    });

    private static string HtmlToText(string html)
    {
        var text = Regex.Replace(html, @"<(br|/p|/h\d|/li|/tr)\s*/?>", "\n", RegexOptions.IgnoreCase);
        text = System.Net.WebUtility.HtmlDecode(Regex.Replace(text, "<[^>]+>", " "));
        return Regex.Replace(Regex.Replace(text, @"[ \t]+", " "), @"\n\s*\n+", "\n").Trim();
    }

    [McpServerTool(Name = "writer_save", Title = "Salva documento Writer"), McpPerm(McpCategory.Write, usesPath: true)]
    [Description("Salva il documento Writer nel formato deciso dall'estensione: .docx, .pdf, .html, .md, .txt. Senza percorso usa quello del documento.")]
    public static async Task<string> Save([Description("Id da list_documents")] string id, [Description("Percorso assoluto di destinazione")] string? path = null)
    {
        var (session, html, target) = await Safe(() =>
        {
            var s = AppTools.Find(id); var d = Doc(s);
            return (s, d.Html, path ?? s.Path ?? throw new McpException("Serve un percorso."));
        });
        await Bg(() =>
        {
            var dir = Path.GetDirectoryName(target);
            EnsureFolder(dir);
            DocumentIO.SaveWriter(html, target);
            return 0;
        });
        if (target.EndsWith(".docx", StringComparison.OrdinalIgnoreCase)) await Safe(() => { session.Path = target; session.IsDirty = false; return 0; });
        return "salvato: " + target;
    }
}
