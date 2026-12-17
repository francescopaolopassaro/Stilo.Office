using System.IO.Compression;
using System.Security;
using System.Text;

namespace Stilo.Office.Project;

/// <summary>Writes the project as an Excel workbook (.xlsx): one sheet per topic, with real numbers, dates and the project currency.</summary>
public static class ExcelExport
{
    /// <summary>Texts for sheet names and column headings, so the export follows the interface language.</summary>
    public delegate string Translate(string key);

    internal sealed record Sheet(string Name, string[] Head, List<object?[]> Rows) { public HashSet<int> MoneyRows { get; } = new(); }

    public static void Save(ProjectPlan p, string path, Translate tr)
    {
        using var fs = File.Create(path);
        Write(p, fs, tr);
    }

    public static byte[] ToBytes(ProjectPlan p, Translate tr)
    {
        using var ms = new MemoryStream();
        Write(p, ms, tr);
        return ms.ToArray();
    }

    private static List<Sheet> Build(ProjectPlan p, Translate t)
    {
        p.Schedule();
        var evm = Economics.Compute(p);
        var sheets = new List<Sheet>();
        string Name(int? id) => p.Resources.FirstOrDefault(r => r.Id == id)?.Name ?? "";
        string Role(ProjectResource r) => p.RoleOf(r)?.Name ?? "";
        string Office(int? id) => p.Offices.FirstOrDefault(o => o.Id == id)?.Name ?? "";
        var byRes = p.TotalsByResource();

        var sum = new Sheet(t("x.summary"), [t("x.indicator"), t("x.value")], new());
        void S(string k, object? v, bool money = false) { if (money) sum.MoneyRows.Add(sum.Rows.Count); sum.Rows.Add([t(k), v]); }
        S("x.project", p.Name); S("x.currency", p.Currency);
        S("x.start", p.Tasks.Count > 0 ? p.Tasks.Min(x => x.Start) : p.Start); S("x.finish", p.Tasks.Count > 0 ? p.Tasks.Max(x => x.Finish) : p.Start);
        S("x.statusDate", evm.Date); S("x.budget", p.Budget, true); S("x.bac", evm.Bac, true); S("x.pv", evm.Pv, true); S("x.ev", evm.Ev, true); S("x.ac", evm.Ac, true);
        S("x.cpi", Math.Round(evm.Cpi, 3)); S("x.spi", Math.Round(evm.Spi, 3)); S("x.eac", evm.Eac, true); S("x.etc", evm.Etc, true); S("x.vac", evm.Vac, true);
        S("x.revenue", p.Revenue, true); S("x.plannedMargin", evm.PlannedMargin, true); S("x.forecastMargin", evm.ForecastMargin, true); S("x.marginPct", Math.Round(evm.ForecastMarginPct, 1));
        sheets.Add(sum);

        var tasks = new Sheet(t("x.tasks"), [t("x.wbs"), t("x.name"), t("x.start"), t("x.finish"), t("x.days"), t("x.percent"), t("x.depends"), t("x.assigned"), t("x.hours"), t("x.cost"), t("x.actual"), t("x.critical")], new());
        foreach (var x in p.Tasks)
            tasks.Rows.Add([x.Wbs, new string(' ', (x.OutlineLevel - 1) * 2) + x.Name, x.Start, x.Finish, x.DurationDays, x.PercentComplete / 100.0, DependencyText.Format(x.Predecessors),
                string.Join(", ", x.Assignments.Select(a => Name(a.ResourceId))), p.WorkHours(x), p.Cost(x), x.IsSummary ? null : x.ActualCost, x.IsCritical ? t("x.yes") : ""]);
        sheets.Add(tasks);

        var team = new Sheet(t("x.team"), [t("x.name"), t("x.role"), t("x.rate"), t("x.hours"), t("x.cost"), t("x.workMode"), t("x.office"), t("x.email")], new());
        foreach (var r in p.Resources)
            team.Rows.Add([r.Name, Role(r), p.RateOf(r), byRes[r.Id].Hours, byRes[r.Id].Cost, t("workmode." + r.WorkMode.ToString().ToLowerInvariant()), Office(r.OfficeId), r.Email]);
        sheets.Add(team);

        var roles = new Sheet(t("x.roles"), [t("x.role"), t("x.rate"), t("x.people"), t("x.hours"), t("x.cost")], new());
        foreach (var r in p.TotalsByRole()) roles.Rows.Add([r.Role?.Name ?? t("x.noRole"), r.Role?.Rate, r.People, r.Hours, r.Cost]);
        sheets.Add(roles);

        var costs = new Sheet(t("x.costs"), [t("x.name"), t("x.category"), t("x.provider"), t("x.owner"), t("x.amount"), t("x.date"), t("x.monthly"), t("x.months"), t("x.total"), t("x.actual"), t("x.forecast")], new());
        foreach (var c in p.CostItems) costs.Rows.Add([c.Name, t("cost." + c.Category.ToString().ToLowerInvariant()), c.Provider, Name(c.OwnerId), c.Amount, c.Date, c.Monthly ? t("x.yes") : "", c.Monthly ? c.Months : null, c.Total, c.ActualToDate, Economics.ForecastOf(p, c)]);
        sheets.Add(costs);

        var fin = new Sheet(t("x.finops"), [t("x.category"), t("x.planned"), t("x.actual"), t("x.forecast"), t("x.cap"), t("x.share")], new());
        foreach (var cat in new[] { CostCategory.Cloud, CostCategory.Ai })
        {
            var f = Economics.FinOps(p, cat);
            fin.Rows.Add([t("cost." + cat.ToString().ToLowerInvariant()), f.Planned, f.Actual, f.Forecast, f.Cap, f.ShareOfCost / 100.0]);
        }
        sheets.Add(fin);

        var abs = new Sheet(t("x.absences"), [t("x.name"), t("x.kind"), t("x.from"), t("x.to"), t("x.notes")], new());
        foreach (var a in p.Absences) abs.Rows.Add([Name(a.ResourceId), t("absence." + a.Kind.ToString().ToLowerInvariant()), a.Start, a.End, a.Notes]);
        sheets.Add(abs);

        var meet = new Sheet(t("x.meetings"), [t("x.title"), t("x.date"), t("x.minutes"), t("x.place"), t("x.office"), t("x.attendees")], new());
        foreach (var m in p.Meetings) meet.Rows.Add([m.Title, m.Start, m.Minutes, t("place." + m.Place.ToString().ToLowerInvariant()), Office(m.OfficeId), string.Join(", ", m.Attendees.Select(i => Name(i)))]);
        sheets.Add(meet);

        var offices = new Sheet(t("x.offices"), [t("x.name"), t("x.address")], new());
        foreach (var o in p.Offices) offices.Rows.Add([o.Name, o.Address]);
        sheets.Add(offices);

        var adrs = new Sheet(t("x.adrs"), [t("x.id"), t("x.title"), t("x.status"), t("x.date"), t("x.owner"), t("x.context"), t("x.decision"), t("x.consequences")], new());
        foreach (var a in p.Adrs) adrs.Rows.Add([a.Code, a.Title, t("adr." + a.Status.ToString().ToLowerInvariant()), a.Date, Name(a.OwnerId), a.Context, a.Decision, a.Consequences]);
        sheets.Add(adrs);

        var books = new Sheet(t("x.runbooks"), [t("x.id"), t("x.title"), t("x.service"), t("x.severity"), t("x.owner"), t("x.lastReviewed"), t("x.nextReview"), t("x.steps")], new());
        foreach (var r in p.Runbooks) books.Rows.Add([r.Code, r.Title, r.Service, t("rb." + r.Severity.ToString().ToLowerInvariant()), Name(r.OwnerId), r.LastReviewed, r.NextReview, r.Steps.Count]);
        sheets.Add(books);

        var specs = new Sheet(t("x.specs"), [t("x.id"), t("x.title"), t("x.version"), t("x.status"), t("x.owner"), t("x.requirements"), t("x.done")], new());
        foreach (var s in p.Specs) specs.Rows.Add([s.Code, s.Title, s.Version, t("spec." + s.Status.ToString().ToLowerInvariant()), Name(s.OwnerId), s.Requirements.Count, s.DoneCount]);
        sheets.Add(specs);

        var reqs = new Sheet(t("x.requirementsSheet"), [t("x.id"), t("x.specification"), t("x.priority"), t("x.requirement"), t("x.acceptance"), t("x.task"), t("x.done")], new());
        foreach (var s in p.Specs) foreach (var r in s.Requirements)
            reqs.Rows.Add([s.Code + "/R" + r.Id, s.Title, t("prio." + r.Priority.ToString().ToLowerInvariant()), r.Text, r.Acceptance, p.Tasks.FirstOrDefault(x => x.Id == r.TaskId)?.Name, r.Done ? t("x.yes") : ""]);
        sheets.Add(reqs);

        var risks = new Sheet(t("x.risks"), [t("x.title"), t("x.probability"), t("x.impact"), t("x.score"), t("x.owner"), t("x.mitigation"), t("x.status")], new());
        foreach (var r in p.Risks.OrderByDescending(r => r.Score)) risks.Rows.Add([r.Title, r.Probability, r.Impact, r.Score, Name(r.OwnerId), r.Mitigation, t("risk." + r.Status.ToString().ToLowerInvariant())]);
        sheets.Add(risks);
        return sheets;
    }

    // ── xlsx ─────────────────────────────────────────────────────────────────────────────

    private static string Col(int i) { var s = ""; for (i++; i > 0; i = (i - 1) / 26) s = (char)('A' + (i - 1) % 26) + s; return s; }
    private static string Esc(string s) => SecurityElement.Escape(s) ?? "";

    private static void Entry(ZipArchive z, string name, string content)
    {
        var e = z.CreateEntry(name);
        using var w = new StreamWriter(e.Open(), new UTF8Encoding(false));
        w.Write(content);
    }

    private static string SafeName(string n, HashSet<string> used)
    {
        var s = new string(n.Where(c => !"[]:*?/\\".Contains(c)).ToArray()).Trim();
        if (s.Length == 0) s = "Sheet";
        if (s.Length > 31) s = s[..31];
        var b = s; var i = 2;
        while (!used.Add(s.ToLowerInvariant())) s = b[..Math.Min(b.Length, 28)] + " " + i++;
        return s;
    }

    private static void Write(ProjectPlan p, Stream stream, Translate tr) => WriteBook(Build(p, tr), Currencies.Find(p.Currency).Symbol, stream, tr);

    internal static void WriteBook(List<Sheet> sheets, string symbol, Stream stream, Translate tr)
    {
        var used = new HashSet<string>();
        var names = sheets.Select(s => SafeName(s.Name, used)).ToList();
        var sym = symbol.Replace("\"", "");
        using var z = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        Entry(z, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>"
            + string.Concat(sheets.Select((_, i) => $"<Override PartName=\"/xl/worksheets/sheet{i + 1}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>")) + "</Types>");
        Entry(z, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
        Entry(z, "xl/workbook.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>"
            + string.Concat(names.Select((n, i) => $"<sheet name=\"{Esc(n)}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>")) + "</sheets></workbook>");
        Entry(z, "xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
            + string.Concat(sheets.Select((_, i) => $"<Relationship Id=\"rId{i + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{i + 1}.xml\"/>"))
            + $"<Relationship Id=\"rId{sheets.Count + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
        // styles: 0 normal, 1 header, 2 date, 3 money, 4 percent
        Entry(z, "xl/styles.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
            + $"<numFmts count=\"2\"><numFmt numFmtId=\"164\" formatCode=\"#,##0.00\\ &quot;{Esc(sym)}&quot;\"/><numFmt numFmtId=\"165\" formatCode=\"dd/mm/yyyy\"/></numFmts>"
            + "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font></fonts>"
            + "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF2F7D3E\"/></patternFill></fill></fills>"
            + "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>"
            + "<cellXfs count=\"5\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/><xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/>"
            + "<xf numFmtId=\"165\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/><xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/><xf numFmtId=\"9\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/></cellXfs></styleSheet>");

        for (var i = 0; i < sheets.Count; i++)
        {
            var sh = sheets[i];
            var moneyCols = sh.Head.Select((h, c) => (h, c)).Where(x => IsMoney(x.h, tr)).Select(x => x.c).ToHashSet();
            var pctCols = sh.Head.Select((h, c) => (h, c)).Where(x => x.h == tr("x.percent") || x.h == tr("x.share")).Select(x => x.c).ToHashSet();
            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><cols>");
            for (var c = 0; c < sh.Head.Length; c++)
            {
                var w = Math.Max(sh.Head[c].Length, sh.Rows.Select(r => (r[c]?.ToString() ?? "").Length).DefaultIfEmpty(0).Max());
                sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{Math.Clamp(w + 3, 10, 60)}\" customWidth=\"1\"/>");
            }
            sb.Append("</cols><sheetData><row r=\"1\">");
            for (var c = 0; c < sh.Head.Length; c++) sb.Append($"<c r=\"{Col(c)}1\" s=\"1\" t=\"inlineStr\"><is><t>{Esc(sh.Head[c])}</t></is></c>");
            sb.Append("</row>");
            for (var r = 0; r < sh.Rows.Count; r++)
            {
                sb.Append($"<row r=\"{r + 2}\">");
                for (var c = 0; c < sh.Head.Length; c++)
                {
                    var v = sh.Rows[r][c];
                    var cell = $"{Col(c)}{r + 2}";
                    switch (v)
                    {
                        case null: break;
                        case DateTime d: sb.Append($"<c r=\"{cell}\" s=\"2\"><v>{d.ToOADate().ToString(System.Globalization.CultureInfo.InvariantCulture)}</v></c>"); break;
                        case string s: if (s.Length > 0) sb.Append($"<c r=\"{cell}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Esc(s)}</t></is></c>"); break;
                        case bool b: sb.Append($"<c r=\"{cell}\" t=\"b\"><v>{(b ? 1 : 0)}</v></c>"); break;
                        default:
                            var n = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
                            var st = pctCols.Contains(c) ? 4 : moneyCols.Contains(c) || sh.MoneyRows.Contains(r) ? 3 : 0;
                            sb.Append($"<c r=\"{cell}\" s=\"{st}\"><v>{n.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}</v></c>");
                            break;
                    }
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData></worksheet>");
            Entry(z, $"xl/worksheets/sheet{i + 1}.xml", sb.ToString());
        }
    }

    private static readonly string[] MoneyKeys = ["x.rate", "x.cost", "x.actual", "x.amount", "x.total", "x.forecast", "x.planned", "x.cap"];
    private static bool IsMoney(string head, Translate tr) => MoneyKeys.Any(k => tr(k) == head);

}
