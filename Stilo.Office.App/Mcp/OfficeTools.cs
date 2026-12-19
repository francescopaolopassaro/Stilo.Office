using System.ComponentModel;
using System.Text;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Stilo.Calc.Engine;
using Stilo.Calc.Models;
using Stilo.Calc.Xlsx;
using Stilo.Documents.Presentation;
using Stilo.Office.Blazor.Documents;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Mcp;

/// <summary>Strumenti di Calc, Presentazioni, Diagrammi e Progetto: creare, leggere, modificare e salvare, come per Writer.</summary>
public static partial class WriterTools
{
    /// <summary>Crea la cartella di destinazione solo se manca l'ultimo livello: un percorso sbagliato di più livelli (errore di battitura del modello) dà un errore invece di creare cartelle a caso.</summary>
    private static void EnsureFolder(string? dir)
    {
        if (string.IsNullOrEmpty(dir) || Directory.Exists(dir)) return;
        var parent = Path.GetDirectoryName(dir.TrimEnd('\\', '/'));
        if (parent is null || !Directory.Exists(parent)) throw new McpException("La cartella non esiste: " + dir + " (controlla il percorso: cartelle mancanti su più livelli non vengono create).");
        Directory.CreateDirectory(dir);
    }

    /// <summary>Porta in primo piano il documento che si sta costruendo e ne ridisegna la vista dopo una modifica fatta in memoria (la vista non si accorgerebbe da sola del cambiamento).</summary>
    private static void Show(OfficeSession s, bool redraw)
    {
        var st = OfficeShellState.Instance;
        if (redraw) { st.ShowHome(); Avalonia.Threading.Dispatcher.UIThread.Post(() => st.Activate(s), Avalonia.Threading.DispatcherPriority.Background); }
        else st.Activate(s);
    }

    private static string Id(OfficeSession s) => s.Id.ToString("N")[..8];

    private static OfficeSession Of(string id, OfficeModule m)
    {
        var s = AppTools.Find(id);
        return s.Module == m ? s : throw new McpException($"Il documento non è del modulo {m}.");
    }

    private static async Task<string> WriteTo(Func<byte[]> bytes, string target)
    {
        await Bg(() =>
        {
            var dir = Path.GetDirectoryName(target);
            EnsureFolder(dir);
            DocumentIO.WriteFile(target, bytes());
            return 0;
        });
        return "salvato: " + target;
    }

    // ── Calc ─────────────────────────────────────────────────────────────────────

    private static void PutCell(CalcEngine e, string sheet, string a1, JsonElement v)
    {
        var addr = CellAddress.FromA1(a1);
        switch (v.ValueKind)
        {
            case JsonValueKind.Number: e.SetCellValue(sheet, addr, v.GetDouble()); break;
            case JsonValueKind.True or JsonValueKind.False: e.SetCellValue(sheet, addr, v.GetBoolean() ? "TRUE" : "FALSE"); break;
            case JsonValueKind.String:
                var s = v.GetString() ?? "";
                if (s.StartsWith('=')) { try { e.SetFormula(sheet, addr, s); } catch (Exception) { e.SetCellValue(sheet, addr, "'" + s); throw new McpException($"Formula non valida in {sheet}!{a1}: {s} (usa i nomi inglesi delle funzioni, es. SUM, AVERAGE, IF, e la virgola come separatore)"); } }
                else if (double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) && !s.StartsWith('0') || s == "0") e.SetCellValue(sheet, addr, d);
                else e.SetCellValue(sheet, addr, s);
                break;
        }
    }

    private static string ColName(int c) { var s = ""; for (c++; c > 0; c = (c - 1) / 26) s = (char)('A' + (c - 1) % 26) + s; return s; }

    [McpServerTool(Name = "calc_create", Title = "Crea foglio di calcolo"), McpPerm(McpCategory.Write)]
    [Description("Crea una cartella di lavoro di Calc e la apre. 'sheets' è una lista di fogli: [{\"name\":\"Vendite\",\"rows\":[[\"Mese\",\"Totale\"],[\"Gen\",120],[\"Feb\",\"=B2*2\"]]}]. Ogni riga è una lista di celle dalla colonna A; un testo che inizia con = è una formula (nomi inglesi delle funzioni: SUM, AVERAGE, IF…; separatore virgola). 'bold_first_row' mette in grassetto la prima riga.")]
    public static Task<object> CalcCreate([Description("Titolo")] string title, [Description("Lista di fogli con le righe")] JsonElement? sheets, [Description("Prima riga in grassetto con sfondo")] bool bold_first_row = true) => Safe<object>(() =>
    {
        var e = CalcEngine.CreateWithDefaultFunctions();
        var list = Items(sheets).ToList();
        if (list.Count == 0) throw new McpException("Serve almeno un foglio con le righe.");
        var n = 0;
        foreach (var sh in list)
        {
            var name = Pick(sh, "name", "nome"); if (name.Length == 0) name = "Sheet" + (++n);
            e.GetOrCreateSheet(name);
            var r = 0;
            foreach (var row in Items(Prop(sh, "rows", "righe", "data")))
            {
                var c = 0;
                foreach (var cell in Items(row)) { PutCell(e, name, ColName(c) + (r + 1), cell); c++; }
                r++;
            }
            if (bold_first_row && r > 0) StyleHeader(e, name, Items(Prop(sh, "rows", "righe", "data")).First());
        }
        e.Recalculate();
        if (e.Sheets.ContainsKey("Sheet1") && list.All(x => Pick(x, "name", "nome") != "Sheet1") && e.Sheets.Count > 1) e.RemoveSheet("Sheet1");   // il foglio vuoto di partenza
        var st = OfficeShellState.Instance;
        var s = st.NewSession(OfficeModule.Calc, null, title, new CalcDoc { Engine = e, Loaded = true });
        s.IsDirty = true; st.Activate(s);
        return new { id = Id(s), title = s.Title };
    });

    private static void StyleHeader(CalcEngine e, string sheet, JsonElement firstRow)
    {
        var w = e.GetOrCreateSheet(sheet); var n = Items(firstRow).Count();
        for (var c = 0; c < n; c++)
        {
            var ad = new CellAddress(0, c); var st = w.GetStyle(ad)?.Clone() ?? new CellStyle();
            st.Bold = true; st.Fill = "#1F2A44"; st.FontColor = "#FFFFFF"; w.SetStyle(ad, st);
        }
    }

    [McpServerTool(Name = "calc_set_cells", Title = "Scrivi celle"), McpPerm(McpCategory.Write)]
    [Description("Scrive celle in un foglio aperto di Calc. 'cells' è un oggetto indirizzo→valore, per esempio {\"A1\":\"Totale\",\"B1\":42,\"B2\":\"=SUM(B1:B1)\"}. Se il foglio non esiste lo crea.")]
    public static Task<string> CalcSetCells([Description("Id da list_documents")] string id, [Description("Nome del foglio")] string sheet, [Description("Oggetto indirizzo→valore")] JsonElement cells) => Safe(() =>
    {
        var s = Of(id, OfficeModule.Calc);
        var e = (s.Document as CalcDoc)?.Engine ?? throw new McpException("Foglio non ancora caricato: aprilo e riprova.");
        e.GetOrCreateSheet(sheet); var n = 0;
        if (cells.ValueKind == JsonValueKind.String) { try { cells = JsonDocument.Parse(cells.GetString()!).RootElement.Clone(); } catch (JsonException) { } }
        foreach (var p in cells.EnumerateObject()) { PutCell(e, sheet, p.Name, p.Value); n++; }
        e.Recalculate(); s.IsDirty = true; Show(s, true);
        return $"scritte {n} celle in '{sheet}'";
    });

    [McpServerTool(Name = "calc_read", Title = "Leggi il foglio", ReadOnly = true), McpPerm(McpCategory.Read)]
    [Description("Restituisce il contenuto di un documento Calc aperto (celle e formule, foglio per foglio).")]
    public static Task<string> CalcRead([Description("Id da list_documents")] string id) => Bg(() =>
    {
        var e = Ui.Run(() => (Of(id, OfficeModule.Calc).Document as CalcDoc)?.Engine).GetAwaiter().GetResult() ?? throw new McpException("Foglio non ancora caricato.");
        var tmp = Path.Combine(Path.GetTempPath(), "stilo-" + Guid.NewGuid().ToString("N") + ".xlsx");
        try { File.WriteAllBytes(tmp, XlsxWorkbook.Export(e)); return OoxmlText.Workbook(tmp); } finally { try { File.Delete(tmp); } catch { } }
    });

    [McpServerTool(Name = "calc_save", Title = "Salva foglio di calcolo"), McpPerm(McpCategory.Write, usesPath: true)]
    [Description("Salva il documento Calc in .xlsx. Senza percorso usa quello del documento.")]
    public static async Task<string> CalcSave([Description("Id da list_documents")] string id, [Description("Percorso assoluto di destinazione (.xlsx)")] string? path = null)
    {
        var (s, e, target) = await Safe(() => { var s = Of(id, OfficeModule.Calc); return (s, (s.Document as CalcDoc)?.Engine ?? throw new McpException("Foglio non caricato."), path ?? s.Path ?? throw new McpException("Serve un percorso.")); });
        var r = await WriteTo(() => XlsxWorkbook.Export(e), target);
        await Safe(() => { s.Path = target; s.IsDirty = false; return 0; });
        return r;
    }

    // ── Presentazioni ────────────────────────────────────────────────────────────

    [McpServerTool(Name = "slides_create", Title = "Crea presentazione"), McpPerm(McpCategory.Write)]
    [Description("Crea una presentazione con lo stile Stilo e la apre. 'slides' è una lista: [{\"title\":\"Obiettivi\",\"bullets\":[\"Punto uno\",\"Punto due\"]}]. La prima diapositiva (titolo + sottotitolo) è aggiunta in automatico.")]
    public static Task<object> SlidesCreate([Description("Titolo della presentazione")] string title, [Description("Lista di diapositive")] JsonElement? slides, [Description("Sottotitolo")] string? subtitle = null) => Safe<object>(() =>
    {
        var deck = TemplateFactory.BuildDeck(title, subtitle ?? "", Items(slides).Select(x => new TemplateFactory.DeckSlide(Pick(x, "title", "titolo"), Strings(Prop(x, "bullets", "points", "punti", "body", "text")))));
        var st = OfficeShellState.Instance;
        var s = st.NewSession(OfficeModule.Presentations, null, title, new DeckDoc { Deck = deck, Loaded = true });
        s.IsDirty = true; st.Activate(s);
        return new { id = Id(s), title = s.Title, slides = deck.Slides.Count };
    });

    [McpServerTool(Name = "slides_read", Title = "Leggi la presentazione", ReadOnly = true), McpPerm(McpCategory.Read)]
    [Description("Restituisce il testo di tutte le diapositive di una presentazione aperta.")]
    public static Task<string> SlidesRead([Description("Id da list_documents")] string id) => Bg(() =>
    {
        var deck = Ui.Run(() => (Of(id, OfficeModule.Presentations).Document as DeckDoc)?.Deck).GetAwaiter().GetResult() ?? throw new McpException("Presentazione non ancora caricata.");
        var tmp = Path.Combine(Path.GetTempPath(), "stilo-" + Guid.NewGuid().ToString("N") + ".pptx");
        try { File.WriteAllBytes(tmp, PptxExport.Export(deck)); return OoxmlText.Slides(tmp); } finally { try { File.Delete(tmp); } catch { } }
    });

    [McpServerTool(Name = "slides_save", Title = "Salva presentazione"), McpPerm(McpCategory.Write, usesPath: true)]
    [Description("Salva la presentazione in .pptx. Senza percorso usa quello del documento.")]
    public static async Task<string> SlidesSave([Description("Id da list_documents")] string id, [Description("Percorso assoluto di destinazione (.pptx)")] string? path = null)
    {
        var (s, deck, target) = await Safe(() => { var s = Of(id, OfficeModule.Presentations); return (s, (s.Document as DeckDoc)?.Deck ?? throw new McpException("Presentazione non caricata."), path ?? s.Path ?? throw new McpException("Serve un percorso.")); });
        var r = await WriteTo(() => PptxExport.Export(deck), target);
        await Safe(() => { s.Path = target; s.IsDirty = false; return 0; });
        return r;
    }

    // ── Diagrammi ────────────────────────────────────────────────────────────────

    [McpServerTool(Name = "diagram_create", Title = "Crea diagramma"), McpPerm(McpCategory.Write)]
    [Description("Crea un diagramma da codice Mermaid (flowchart, sequence, class, state, er, gantt…) e lo apre nel modulo Diagrammi. Esempio: \"flowchart TD\\n A[Inizio] --> B{Scelta}\\n B -->|sì| C[Fine]\".")]
    public static Task<object> DiagramCreate([Description("Titolo")] string title, [Description("Codice Mermaid")] string mermaid) => Safe<object>(() =>
    {
        if (string.IsNullOrWhiteSpace(mermaid)) throw new McpException("Serve il codice Mermaid.");
        // Mermaid → forme vere (VSDX in memoria): le forme esistono subito, senza dover premere «Render».
        var page = Stilo.Documents.Visio.MermaidConverter.FromMermaid(mermaid, 150, 56, 60, 70);
        var vdoc = new Stilo.Documents.Visio.VisioDocument { Title = title }; vdoc.Pages.Add(page);
        var bytes = Stilo.Documents.Visio.VisioExportEngine.Export(vdoc);
        var st = OfficeShellState.Instance;
        var s = st.NewSession(OfficeModule.Diagrams, null, title, new DiagramDoc { Bytes = bytes, FileName = title + ".vsdx", Loaded = true });
        s.IsDirty = true; st.Activate(s);
        return new { id = Id(s), title = s.Title };
    });

    [McpServerTool(Name = "diagram_read", Title = "Leggi il diagramma", ReadOnly = true), McpPerm(McpCategory.Read)]
    [Description("Restituisce il diagramma aperto come codice Mermaid.")]
    public static Task<string> DiagramRead([Description("Id da list_documents")] string id) => Bg(() =>
    {
        var d = Ui.Run(() => Of(id, OfficeModule.Diagrams).Document as DiagramDoc).GetAwaiter().GetResult();
        if (d?.Snapshot is { } snap) return Encoding.UTF8.GetString(snap(".mmd"));
        if (d?.Bytes is { } b) return Encoding.UTF8.GetString(b);
        var path = Ui.Run(() => Of(id, OfficeModule.Diagrams).Path).GetAwaiter().GetResult();
        return path is not null && File.Exists(path) ? File.ReadAllText(path) : throw new McpException("Diagramma non ancora caricato: attiva la sua scheda e riprova.");
    });

    [McpServerTool(Name = "diagram_save", Title = "Salva diagramma"), McpPerm(McpCategory.Write, usesPath: true)]
    [Description("Salva il diagramma nel formato deciso dall'estensione: .vsdx, .mmd, .sdi.")]
    public static async Task<string> DiagramSave([Description("Id da list_documents")] string id, [Description("Percorso assoluto di destinazione")] string path)
    {
        var (s, d) = await Safe(() => { var s = Of(id, OfficeModule.Diagrams); return (s, s.Document as DiagramDoc); });
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (d?.Snapshot is null) throw new McpException("Il diagramma non è ancora caricato: porta in primo piano la sua scheda (activate_document) e riprova.");
        var r = await WriteTo(() => d.Snapshot!(ext), path);
        await Safe(() => { s.Path = path; s.IsDirty = false; return 0; });
        return r;
    }

    // ── Progetto ─────────────────────────────────────────────────────────────────

    [McpServerTool(Name = "project_create", Title = "Crea progetto"), McpPerm(McpCategory.Write)]
    [Description("Crea un piano di progetto e lo apre. 'tasks' è una lista: [{\"name\":\"Analisi\",\"days\":5,\"level\":1,\"predecessors\":\"\",\"resource\":\"Anna\",\"percent\":0}]. 'level' è il livello nella struttura (1 = principale; un compito con sotto-compiti più profondi diventa un riepilogo), 'predecessors' i numeri dei compiti precedenti (es. \"2\", \"3SS+2\"), 'days' 0 = traguardo. 'resources' è la lista dei nomi delle persone.")]
    public static Task<object> ProjectCreate([Description("Nome del progetto")] string name, [Description("Lista di compiti")] JsonElement? tasks, [Description("Data di inizio AAAA-MM-GG")] string? start = null, [Description("Nomi delle persone")] JsonElement? resources = null) => Safe<object>(() =>
    {
        var plan = new ProjectPlan { Name = name };
        if (DateTime.TryParse(start, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)) plan.Start = d.Date;
        foreach (var r in Strings(resources)) plan.Resources.Add(new ProjectResource { Id = plan.Resources.Count + 1, Name = r });
        var id = 1;
        foreach (var x in Items(tasks))
        {
            var t = new ProjectTask { Id = id++, Name = Pick(x, "name", "nome", "title"), OutlineLevel = int.TryParse(Pick(x, "level", "livello"), out var lv) && lv > 0 ? lv : 1 };
            if (double.TryParse(Pick(x, "days", "durata", "duration"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var days)) t.DurationDays = days;
            if (double.TryParse(Pick(x, "percent", "progress", "avanzamento"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pc)) t.PercentComplete = Math.Clamp(pc, 0, 100);
            t.Notes = Pick(x, "notes", "note") is { Length: > 0 } nt ? nt : null;
            if (DependencyText.TryParse(Pick(x, "predecessors", "predecessori", "after"), out var deps)) foreach (var dep in deps) t.Predecessors.Add(dep);
            var rn = Pick(x, "resource", "risorsa", "assignee");
            if (rn.Length > 0)
            {
                var res = plan.Resources.FirstOrDefault(r => string.Equals(r.Name, rn, StringComparison.OrdinalIgnoreCase));
                if (res is null) { res = new ProjectResource { Id = plan.Resources.Count + 1, Name = rn }; plan.Resources.Add(res); }
                t.Assignments.Add(new Assignment(res.Id, 1));
            }
            plan.Tasks.Add(t);
        }
        var result = plan.Schedule();
        var st = OfficeShellState.Instance;
        var s = st.NewSession(OfficeModule.Project, null, name, plan);
        s.IsDirty = true; st.Activate(s);
        return new { id = Id(s), title = s.Title, tasks = plan.Tasks.Count, warnings = result.Errors.Concat(result.Warnings).ToArray() };
    });

    [McpServerTool(Name = "project_read", Title = "Leggi il progetto", ReadOnly = true), McpPerm(McpCategory.Read)]
    [Description("Restituisce il piano del progetto aperto: compiti con WBS, date, durata, avanzamento, predecessori, risorse e cammino critico.")]
    public static Task<object> ProjectRead([Description("Id da list_documents")] string id) => Safe<object>(() =>
    {
        var plan = Of(id, OfficeModule.Project).Document as ProjectPlan ?? throw new McpException("Progetto non caricato.");
        plan.Schedule();
        return new
        {
            name = plan.Name, start = plan.Start.ToString("yyyy-MM-dd"), progress = Math.Round(plan.Progress, 1),
            resources = plan.Resources.Select(r => new { r.Id, r.Name }).ToList(),
            tasks = plan.Tasks.Select(t => new
            {
                t.Id, t.Wbs, t.Name, level = t.OutlineLevel, days = t.DurationDays, percent = t.PercentComplete, summary = t.IsSummary, critical = t.IsCritical,
                start = t.Start.ToString("yyyy-MM-dd"), finish = t.Finish.ToString("yyyy-MM-dd"), predecessors = DependencyText.Format(t.Predecessors),
                people = t.Assignments.Select(a => plan.Resources.FirstOrDefault(r => r.Id == a.ResourceId)?.Name).Where(n => n is not null).ToList(),
            }).ToList(),
        };
    });

    [McpServerTool(Name = "project_update_task", Title = "Modifica compito"), McpPerm(McpCategory.Write)]
    [Description("Modifica un compito del progetto (per numero): nome, giorni, avanzamento in %, predecessori. Con task_id = 0 aggiunge un nuovo compito in fondo.")]
    public static Task<string> ProjectUpdateTask([Description("Id da list_documents")] string id, [Description("Numero del compito (0 = nuovo)")] int task_id,
        string? name = null, double? days = null, double? percent = null, string? predecessors = null, int? level = null) => Safe(() =>
    {
        var s = Of(id, OfficeModule.Project); var plan = s.Document as ProjectPlan ?? throw new McpException("Progetto non caricato.");
        ProjectTask t;
        if (task_id == 0) { t = new ProjectTask { Id = (plan.Tasks.Count == 0 ? 0 : plan.Tasks.Max(x => x.Id)) + 1, Name = name ?? "Nuovo compito" }; plan.Tasks.Add(t); }
        else t = plan.Tasks.FirstOrDefault(x => x.Id == task_id) ?? throw new McpException("Compito inesistente: " + task_id);
        if (name is not null) t.Name = name;
        if (days is not null) t.DurationDays = Math.Max(0, days.Value);
        if (percent is not null) t.PercentComplete = Math.Clamp(percent.Value, 0, 100);
        if (level is not null) t.OutlineLevel = Math.Max(1, level.Value);
        if (predecessors is not null) { t.Predecessors.Clear(); if (DependencyText.TryParse(predecessors, out var deps)) foreach (var d in deps) t.Predecessors.Add(d); }
        var r = plan.Schedule(); s.IsDirty = true; Show(s, true);
        return $"compito {t.Id} '{t.Name}' aggiornato" + (r.Errors.Count > 0 ? "; attenzione: " + string.Join("; ", r.Errors) : "");
    });

    [McpServerTool(Name = "project_save", Title = "Salva progetto"), McpPerm(McpCategory.Write, usesPath: true)]
    [Description("Salva il progetto in un file .sprj (formato di Stilo Project).")]
    public static async Task<string> ProjectSave([Description("Id da list_documents")] string id, [Description("Percorso assoluto di destinazione (.sprj)")] string? path = null)
    {
        var (s, plan, target) = await Safe(() => { var s = Of(id, OfficeModule.Project); return (s, s.Document as ProjectPlan ?? throw new McpException("Progetto non caricato."), path ?? s.Path ?? throw new McpException("Serve un percorso.")); });
        var r = await WriteTo(() => Encoding.UTF8.GetBytes(ProjectFile.ToJson(plan)), target);
        await Safe(() => { s.Path = target; s.IsDirty = false; return 0; });
        return r;
    }
}
