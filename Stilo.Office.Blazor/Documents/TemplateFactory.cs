using System.Text;
using Stilo.Calc.Engine;
using Stilo.Calc.Models;
using Stilo.Office.Core;
using Stilo.Presentation.Colors;
using Stilo.Presentation.Geometry;
using Stilo.Presentation.Models;
using Stilo.Presentation.Style;
using Stilo.Presentation.Templates;
using Stilo.Presentation.Text;

namespace Stilo.Office.Blazor.Documents;

/// <summary>Modelli della home: ognuno crea il documento già compilato (contenuto in inglese) e apre la sessione nell'editor.</summary>
public static class TemplateFactory
{
    public static bool Open(string id)
    {
        try
        {
            var st = OfficeShellState.Instance;
            switch (id)
            {
                case "blank": st.NewSession(OfficeModule.Writer); return true;
                case "letter": st.NewSession(OfficeModule.Writer, null, "Business letter", new WriterDoc { Html = LetterHtml(), Loaded = true }); return true;
                case "cv": st.NewSession(OfficeModule.Writer, null, "Curriculum Vitae", new WriterDoc { Html = CvHtml(), Loaded = true }); return true;
                case "report": st.NewSession(OfficeModule.Writer, null, "Business report", new WriterDoc { Html = ReportHtml(), Loaded = true }); return true;
                case "deck": st.NewSession(OfficeModule.Presentations, null, "Business presentation", new DeckDoc { Deck = Deck(), Loaded = true }); return true;
                case "deckblank": st.NewSession(OfficeModule.Presentations); return true;
                case "invoice": st.NewSession(OfficeModule.Calc, null, "Invoice", new CalcDoc { Engine = Invoice(), Loaded = true }); return true;
                case "budget": st.NewSession(OfficeModule.Calc, null, "Monthly budget", new CalcDoc { Engine = Budget(), Loaded = true }); return true;
                case "sales": st.NewSession(OfficeModule.Calc, null, "Sales report", new CalcDoc { Engine = Sales(), Loaded = true }); return true;
                case "loan": st.NewSession(OfficeModule.Calc, null, "Loan calculator", new CalcDoc { Engine = Loan(), Loaded = true }); return true;
                case "pivotsales": st.NewSession(OfficeModule.Calc, null, "Sales analysis", new CalcDoc { Engine = PivotSales(), Loaded = true }); return true;
                case "kpi": st.NewSession(OfficeModule.Calc, null, "KPI dashboard", new CalcDoc { Engine = KpiSheet(), Loaded = true }); return true;
                case "inventory": st.NewSession(OfficeModule.Calc, null, "Inventory", new CalcDoc { Engine = Inventory(), Loaded = true }); return true;
                case "tasks": st.NewSession(OfficeModule.Calc, null, "Task tracker", new CalcDoc { Engine = Tasks(), Loaded = true }); return true;
                case "sheetblank": st.NewSession(OfficeModule.Calc); return true;
                case "pdf":
                {
                    var data = Task.Run(async () => { using var s = await new Stilo.Documents.Converters.HtmlToPdfConverter().ConvertAsync("<html><body>" + LetterHtml() + "</body></html>"); using var ms = new MemoryStream(); await s.CopyToAsync(ms); return ms.ToArray(); }).GetAwaiter().GetResult();
                    st.NewSession(OfficeModule.Pdf, null, "Business letter.pdf", new PdfDoc { Bytes = data, FileName = "Business letter.pdf", Loaded = true }); return true;
                }
                case "orgchart":
                {
                    var page = OrgChartPage();
                    var d = new Stilo.Diagrams.Models.DDoc { Title = "Organization chart" }; d.Pages[0] = page;
                    st.NewSession(OfficeModule.Diagrams, null, "Organization chart", new DiagramDoc { Bytes = Encoding.UTF8.GetBytes(d.ToJson()), FileName = "organization-chart.sdi", Loaded = true }); return true;
                }
                case "diagblank": st.NewSession(OfficeModule.Diagrams); return true;
            }
        }
        catch (Exception ex) { Console.Error.WriteLine("[Stilo.Office] Template " + id + ": " + ex.Message); }
        return false;
    }

    // ── Writer ──────────────────────────────────────────────────

    private const string Navy = "#1F2A44", Gold = "#C9A04A", Cream = "#F6F1E4", Ink = "#2A2418", Grey = "#6B6455";
    private const string Serif = "Georgia,'Times New Roman',serif", Sans = "'Segoe UI',Calibri,Arial,sans-serif";

    private static string H3(string t) => $"<h3 style=\"font-family:{Sans};font-size:12px;letter-spacing:.16em;text-transform:uppercase;color:{Navy};border-bottom:2px solid {Gold};padding-bottom:4px;margin:20px 0 8px\">{t}</h3>";

    private static string P(string text, string extra = "") => $"<p style=\"font-family:{Sans};font-size:13px;color:{Ink};line-height:1.65;{extra}\">{text}</p>";

    private static string LetterHtml() =>
        $"<table style=\"width:100%;border-collapse:collapse\"><tr>" +
        $"<td style=\"background:{Navy};padding:22px 28px;vertical-align:middle\"><p style=\"margin:0;font-family:{Serif};font-size:26px;color:#fff;letter-spacing:.08em\">NORTHWIND &amp; PARTNERS</p><p style=\"margin:4px 0 0;font-family:{Sans};font-size:11px;letter-spacing:.24em;color:#E3C06B\">STRATEGY · FINANCE · OPERATIONS</p></td>" +
        $"<td style=\"background:{Navy};padding:22px 28px;text-align:right;vertical-align:middle;font-family:{Sans};font-size:11px;color:#D9DDE8;line-height:1.6\">120 Market Street, Suite 400<br/>San Francisco, CA 94105<br/>+1 (415) 555-0142 · hello@northwind.example</td></tr>" +
        $"<tr><td colspan=\"2\" style=\"background:{Gold};height:4px;padding:0\"></td></tr></table>" +
        $"<p style=\"font-family:{Sans};font-size:12px;color:{Grey};margin:26px 0 22px\">March 14, 2026</p>" +
        P("<strong>Ms. Rebecca Thornton</strong><br/>Director of Operations<br/>Harbor Logistics Group<br/>88 Pier Avenue, Oakland, CA 94607", "margin:0 0 22px") +
        P("<strong>Re: Proposal for a 12-month operations improvement program</strong>", "margin:0 0 16px") +
        P("Dear Ms. Thornton,") +
        P("Thank you for the time you and your team gave us last week. Having reviewed the figures you shared, we are confident that Harbor Logistics can reduce its cost per shipment by 8–12% within the first year, without any change to service levels.", "text-align:justify") +
        P("Our proposal rests on three pillars: a baseline assessment of your current workflows, a pilot in the Oakland hub with weekly reporting, and a structured roll-out to the remaining sites. Each phase has clear deliverables and a fixed fee, so you always know what you are getting and what it costs.", "text-align:justify") +
        P("I would welcome the chance to walk you through the plan in person. Please let me know a time that suits you in the next two weeks, and I will bring the detailed timeline and the case studies we discussed.", "text-align:justify") +
        P("Kind regards,", "margin-top:22px") +
        $"<p style=\"font-family:{Serif};font-size:22px;color:{Navy};font-style:italic;margin:14px 0 2px\">Daniel Whitmore</p>" +
        $"<p style=\"font-family:{Sans};font-size:12px;color:{Grey};margin:0\">Managing Partner · Northwind &amp; Partners</p>";

    private static string Dots(int n) => string.Concat(Enumerable.Repeat("●", n)) + string.Concat(Enumerable.Repeat("○", 5 - n));

    private static string CvHtml() => BuildCv(new CvData(
        "ALEXANDRA MORGAN", "SENIOR PRODUCT DESIGNER",
        ["alexandra.morgan@example.com", "+1 (555) 014-2277", "Seattle, WA", "linkedin.com/in/alexandramorgan", "alexandramorgan.design"],
        "Product designer with 10+ years of experience shaping digital products used by millions. I combine research, systems thinking and craft to turn complex problems into simple, delightful experiences — and I enjoy leading teams that do the same.",
        [new CvSkill("Product strategy", 5), new CvSkill("UX research", 5), new CvSkill("Interaction design", 5), new CvSkill("Design systems", 4), new CvSkill("Prototyping (Figma)", 5), new CvSkill("Data analysis", 3)],
        ["English — native", "Spanish — fluent", "French — intermediate"],
        [new CvEducation("M.Des. Interaction Design", "University of Washington", "2012 – 2014"), new CvEducation("B.A. Visual Communication", "Oregon State University", "2008 – 2012")],
        [new CvJob("Lead Product Designer", "Lumen Health", "2021 – Present", ["Led a team of 7 designers across mobile and web, shipping the redesigned patient app (4.8★, +38% weekly active users).", "Built the company design system, cutting design-to-build time by 40%.", "Partnered with product and engineering to define a 3-year experience roadmap."]),
         new CvJob("Senior Product Designer", "Brightpath", "2017 – 2021", ["Designed the onboarding flow that raised activation from 41% to 63%.", "Ran 120+ user interviews and usability studies that informed the pricing redesign.", "Mentored 5 junior designers; two were promoted within 18 months."]),
         new CvJob("Product Designer", "Studio Kite", "2014 – 2017", ["Delivered web and mobile projects for 15+ clients in fintech, retail and education.", "Introduced a lightweight research practice adopted across the agency."])],
        "Red Dot Design Award 2023 · Speaker, Config 2022 · Featured in <em>Fast Company</em> “Most Innovative Health Apps” 2022", CvLabels.For("en")));

    private static string Esc(string? t) => System.Net.WebUtility.HtmlEncode(t ?? "");

    /// <summary>Costruisce il curriculum con lo stesso aspetto del modello (intestazione blu, colonna crema, dettagli oro) a partire dai dati.</summary>
    public static string BuildCv(CvData d)
    {
        var sb = new StringBuilder();
        var l = d.Labels;
        sb.Append("<table style=\"width:100%;border-collapse:collapse\">");
        sb.Append($"<tr><td colspan=\"2\" style=\"background:{Navy};padding:30px 32px\"><p style=\"margin:0;font-family:{Serif};font-size:36px;color:#fff;letter-spacing:.06em\">{Esc(d.Name).ToUpperInvariant()}</p><p style=\"margin:8px 0 0;font-family:{Sans};font-size:12px;letter-spacing:.28em;color:#E3C06B;font-weight:700\">{Esc(d.Headline).ToUpperInvariant()}</p></td></tr>");
        sb.Append($"<tr><td colspan=\"2\" style=\"background:{Gold};height:4px;padding:0\"></td></tr>");
        sb.Append($"<tr><td style=\"width:33%;vertical-align:top;background:{Cream};padding:22px 22px\">");
        if (d.Contacts.Length > 0) { sb.Append(H3(Esc(l.Contact))); sb.Append($"<p style=\"font-family:{Sans};font-size:12px;color:{Ink};line-height:1.9;margin:0\">{string.Join("<br/>", d.Contacts.Select(Esc))}</p>"); }
        if (d.Skills.Length > 0)
        {
            sb.Append(H3(Esc(l.Skills)));
            foreach (var s in d.Skills) sb.Append($"<p style=\"font-family:{Sans};font-size:12px;color:{Ink};margin:0 0 7px\">{Esc(s.Name)}<br/><span style=\"color:{Gold};letter-spacing:.18em;font-size:11px\">{Dots(Math.Clamp(s.Level, 0, 5))}</span></p>");
        }
        if (d.Languages.Length > 0) { sb.Append(H3(Esc(l.Languages))); sb.Append($"<p style=\"font-family:{Sans};font-size:12px;color:{Ink};line-height:1.8;margin:0\">{string.Join("<br/>", d.Languages.Select(Esc))}</p>"); }
        if (d.Education.Length > 0)
        {
            sb.Append(H3(Esc(l.Education)));
            var first = true;
            foreach (var e in d.Education) { sb.Append($"<p style=\"font-family:{Sans};font-size:12px;color:{Ink};line-height:1.6;margin:{(first ? "0" : "10px 0 0")}\"><strong>{Esc(e.Title)}</strong><br/>{Esc(e.School)}<br/><span style=\"color:{Grey}\">{Esc(e.When)}</span></p>"); first = false; }
        }
        sb.Append("</td><td style=\"vertical-align:top;padding:22px 30px\">");
        if (!string.IsNullOrWhiteSpace(d.Profile)) { sb.Append(H3(Esc(l.Profile))); sb.Append($"<p style=\"font-family:{Sans};font-size:13px;color:{Ink};line-height:1.65;text-align:justify;margin:0\">{Esc(d.Profile)}</p>"); }
        if (d.Jobs.Length > 0)
        {
            sb.Append(H3(Esc(l.Experience)));
            foreach (var j in d.Jobs)
            {
                sb.Append($"<p style=\"font-family:{Sans};font-size:14px;color:{Navy};margin:12px 0 0\"><strong>{Esc(j.Role)}</strong></p><p style=\"font-family:{Sans};font-size:12px;color:{Grey};margin:1px 0 6px\"><span style=\"color:#9C7434;font-weight:700\">{Esc(j.Company)}</span> · {Esc(j.When)}</p><ul style=\"margin:0 0 6px 18px;padding:0\">");
                foreach (var b in j.Bullets) sb.Append($"<li style=\"font-family:{Sans};font-size:12.5px;color:{Ink};line-height:1.6\">{Esc(b)}</li>");
                sb.Append("</ul>");
            }
        }
        if (!string.IsNullOrWhiteSpace(d.Extra)) { sb.Append(H3(Esc(l.Extra))); sb.Append($"<p style=\"font-family:{Sans};font-size:12.5px;color:{Ink};line-height:1.7;margin:0\">{d.Extra}</p>"); }
        sb.Append("</td></tr></table>");
        return sb.ToString();
    }

    private static string Kpi(string value, string label) => $"<td style=\"background:{Cream};border-top:3px solid {Gold};padding:12px 14px;text-align:center;width:25%\"><p style=\"margin:0;font-family:{Serif};font-size:26px;color:{Navy}\">{value}</p><p style=\"margin:3px 0 0;font-family:{Sans};font-size:11px;color:{Grey};letter-spacing:.06em;text-transform:uppercase\">{label}</p></td>";

    private static string Row(string a, string b, string c, string d, bool alt, bool total = false)
    {
        var bg = total ? $"background:{Navy};color:#fff;" : alt ? $"background:{Cream};border-bottom:1px solid #E7DFC9;" : "border-bottom:1px solid #E7DFC9;";
        var chg = total ? "color:#E3C06B;" : "color:#2F7A5C;";
        return $"<tr><td style=\"padding:8px 10px;{bg}\">{(total ? "<strong>" + a + "</strong>" : a)}</td><td style=\"padding:8px 10px;{bg}text-align:right\">{b}</td><td style=\"padding:8px 10px;{bg}text-align:right\">{c}</td><td style=\"padding:8px 10px;{bg}text-align:right;{chg}\"><strong>{d}</strong></td></tr>";
    }

    private static string Th(string t, bool right) => $"<th style=\"background:{Navy};color:#fff;padding:8px 10px;text-align:{(right ? "right" : "left")}\">{t}</th>";

    private static string ReportHtml() =>
        $"<table style=\"width:100%;border-collapse:collapse\"><tr><td style=\"background:{Navy};padding:40px 34px\">" +
        $"<p style=\"margin:0;font-family:{Sans};font-size:11px;letter-spacing:.3em;color:#E3C06B\">ANNUAL BUSINESS REPORT</p>" +
        $"<p style=\"margin:12px 0 6px;font-family:{Serif};font-size:38px;color:#fff;line-height:1.15\">Performance &amp; Outlook 2026</p>" +
        $"<p style=\"margin:0;font-family:{Sans};font-size:13px;color:#D9DDE8\">Northwind &amp; Partners · Prepared for the Board of Directors · March 2026</p></td></tr>" +
        $"<tr><td style=\"background:{Gold};height:4px;padding:0\"></td></tr></table>" +
        H3("Executive summary") +
        P("2025 was a year of disciplined growth. Revenue rose 14% to $48.2 million, operating margin improved by 2.1 points and customer retention reached an all-time high of 94%. This report summarizes results by business unit, highlights the main risks and sets out the priorities for 2026.", "text-align:justify") +
        $"<table style=\"width:100%;border-collapse:separate;border-spacing:8px\"><tr>{Kpi("$48.2M", "Revenue")}{Kpi("+14%", "Growth")}{Kpi("21.4%", "Operating margin")}{Kpi("94%", "Retention")}</tr></table>" +
        H3("1. Results by business unit") +
        $"<table style=\"width:100%;border-collapse:collapse;font-family:{Sans};font-size:12.5px\"><thead><tr>{Th("Business unit", false)}{Th("Revenue 2025", true)}{Th("Revenue 2024", true)}{Th("Change", true)}</tr></thead><tbody>" +
        Row("Advisory", "$21.6M", "$18.9M", "+14.3%", false) + Row("Managed services", "$16.4M", "$14.1M", "+16.3%", true) + Row("Software &amp; data", "$10.2M", "$9.2M", "+10.9%", false) + Row("Total", "$48.2M", "$42.2M", "+14.2%", false, true) +
        "</tbody></table>" +
        H3("2. Key findings") +
        $"<ul style=\"margin:0 0 0 18px;padding:0;font-family:{Sans};font-size:13px;color:{Ink};line-height:1.75\">" +
        "<li><strong>Growth is broad-based.</strong> All three units grew by double digits; managed services led with +16.3%.</li>" +
        "<li><strong>Margins are improving.</strong> Automation of delivery workflows lowered cost of service by 3.4%.</li>" +
        "<li><strong>Clients stay longer.</strong> Average contract length rose from 2.1 to 2.8 years.</li>" +
        "<li><strong>Talent remains the constraint.</strong> Time-to-hire for senior roles is still above 70 days.</li></ul>" +
        H3("3. Risks") +
        P("The main risks are concentration (top five clients are 38% of revenue), wage inflation in specialist roles, and the pace of regulatory change in the financial-services segment. Mitigation plans are in place for each and are reviewed quarterly by the Risk Committee.", "text-align:justify") +
        H3("4. Priorities for 2026") +
        $"<ol style=\"margin:0 0 0 20px;padding:0;font-family:{Sans};font-size:13px;color:{Ink};line-height:1.75\">" +
        "<li>Launch the data platform to existing advisory clients (target: 30 accounts).</li><li>Open a second delivery center to ease the hiring constraint.</li><li>Reduce top-five client concentration below 33%.</li><li>Reach a 23% operating margin.</li></ol>" +
        $"<p style=\"font-family:{Sans};font-size:10.5px;color:{Grey};margin-top:26px;border-top:1px solid #E7DFC9;padding-top:8px\">Figures are unaudited and shown in US dollars. Sample content for illustration.</p>";

    // ── Calc ────────────────────────────────────────────────────

    private sealed class Sh(CalcEngine e, string name)
    {
        public Worksheet W => e.GetOrCreateSheet(name);
        public void V(string a, CellValue v) => e.SetCellValue(name, CellAddress.FromA1(a), v);
        public void F(string a, string f) => e.SetFormula(name, CellAddress.FromA1(a), f);
        public void S(string range, Action<CellStyle> set)
        {
            var parts = range.Split(':'); var a = CellAddress.FromA1(parts[0]); var b = CellAddress.FromA1(parts.Length > 1 ? parts[1] : parts[0]);
            for (var r = Math.Min(a.Row, b.Row); r <= Math.Max(a.Row, b.Row); r++)
                for (var c = Math.Min(a.Column, b.Column); c <= Math.Max(a.Column, b.Column); c++)
                {
                    var ad = new CellAddress(r, c); var st = W.GetStyle(ad)?.Clone() ?? new CellStyle(); set(st); W.SetStyle(ad, st);
                }
        }
        public void Width(int col, double w) => W.SetColumnWidth(col, w);
    }

    private static CalcEngine NewEngine(string sheet, out Sh sh)
    {
        var e = CalcEngine.CreateWithDefaultFunctions(); e.GetOrCreateSheet(sheet); try { e.RemoveSheet("Sheet1"); } catch { } sh = new Sh(e, sheet); sh.W.ShowGridlines = false; return e;
    }

    private static void Head(Sh s, string range) => s.S(range, c => { c.Bold = true; c.Fill = "#1F2A44"; c.FontColor = "#FFFFFF"; });
    private static void Money(Sh s, string range) => s.S(range, c => { c.Format = NumberFormatKind.Currency; c.Currency = "$"; c.Decimals = 2; });
    private static void Underline(Sh s, string range) => s.S(range, c => c.LineBottom = new CellBorderSide { Color = "#E7DFC9" });
    private static void Title(Sh s, string text, string sub)
    {
        s.V("B2", text); s.S("B2", c => { c.Bold = true; c.FontSize = 26; c.FontFamily = "Georgia"; c.FontColor = "#1F2A44"; });
        s.V("B3", sub); s.S("B3", c => { c.Italic = true; c.FontColor = "#6B6455"; });
    }

    private static CalcEngine Invoice()
    {
        var e = NewEngine("Invoice", out var s);
        foreach (var (col, w) in new[] { (0, 36), (1, 300), (2, 70), (3, 110), (4, 120) }) s.Width(col, w);
        s.V("B2", "INVOICE"); s.S("B2", c => { c.Bold = true; c.FontSize = 30; c.FontColor = "#1F2A44"; c.FontFamily = "Georgia"; });
        s.V("E2", "Northwind & Partners"); s.S("E2", c => { c.Bold = true; c.Align = HorizontalAlign.Right; c.FontColor = "#9C7434"; });
        s.V("E3", "120 Market Street, San Francisco"); s.S("E3", c => { c.Align = HorizontalAlign.Right; c.FontColor = "#6B6455"; });
        s.S("B4:E4", c => c.LineTop = new CellBorderSide { Width = 3, Color = "#C9A04A" });
        s.V("B6", "BILL TO"); s.V("D6", "Invoice no."); s.V("E6", "INV-2026-0142");
        s.V("B7", "Harbor Logistics Group"); s.V("D7", "Issue date"); s.V("E7", "Mar 14, 2026");
        s.V("B8", "88 Pier Avenue, Oakland, CA 94607"); s.V("D8", "Due date"); s.V("E8", "Apr 13, 2026");
        s.S("B6", c => { c.Bold = true; c.FontColor = "#9C7434"; }); s.S("D6:D8", c => { c.Bold = true; c.FontColor = "#6B6455"; }); s.S("E6:E8", c => c.Align = HorizontalAlign.Right); s.S("B7", c => c.Bold = true);
        foreach (var (a, t) in new[] { ("B10", "Description"), ("C10", "Qty"), ("D10", "Unit price"), ("E10", "Amount") }) s.V(a, t);
        Head(s, "B10:E10"); s.S("C10:E10", c => c.Align = HorizontalAlign.Right);
        var items = new (string, double, double)[] { ("Operations assessment and baseline report", 1, 4800), ("Pilot program — Oakland hub (per week)", 8, 1250), ("Workflow automation setup", 1, 3600), ("Staff training workshops (per session)", 4, 650), ("Weekly reporting dashboard", 1, 900) };
        for (var i = 0; i < items.Length; i++)
        {
            var r = 11 + i; s.V($"B{r}", items[i].Item1); s.V($"C{r}", items[i].Item2); s.V($"D{r}", items[i].Item3); s.F($"E{r}", $"C{r}*D{r}");
        }
        Underline(s, "B11:E19"); Money(s, "D11:E19"); Money(s, "E21:E24");
        s.V("D21", "Subtotal"); s.F("E21", "SUM(E11:E19)");
        s.V("D22", "Tax rate"); s.V("E22", 0.085); s.S("E22", c => { c.Format = NumberFormatKind.Percent; c.Decimals = 1; c.FontColor = "#2B64B8"; });
        s.V("D23", "Tax"); s.F("E23", "E21*E22");
        s.V("D24", "TOTAL DUE"); s.F("E24", "E21+E23");
        s.S("D21:D23", c => { c.Align = HorizontalAlign.Right; c.FontColor = "#6B6455"; });
        s.S("D24:E24", c => { c.Bold = true; c.FontSize = 14; c.Fill = "#F6F1E4"; c.FontColor = "#1F2A44"; c.LineTop = new CellBorderSide { Width = 2, Color = "#C9A04A" }; }); s.S("D24", c => c.Align = HorizontalAlign.Right);
        s.V("B26", "Payment terms: net 30 days. Bank transfer to IBAN US00 0000 0000 0000 or pay online at northwind.example/pay."); s.S("B26", c => c.FontColor = "#6B6455");
        s.V("B27", "Thank you for your business."); s.S("B27", c => { c.Italic = true; c.FontColor = "#9C7434"; });
        e.Recalculate(); return e;
    }

    private static CalcEngine Budget()
    {
        var e = NewEngine("Budget", out var s);
        foreach (var (col, w) in new[] { (0, 24), (1, 190), (2, 110), (3, 110), (4, 110) }) s.Width(col, w);
        Title(s, "Monthly budget", "Blue figures are inputs; everything else is calculated.");
        void Section(int r, string title) { s.V($"B{r}", title); s.V($"C{r}", "Budget"); s.V($"D{r}", "Actual"); s.V($"E{r}", "Difference"); Head(s, $"B{r}:E{r}"); s.S($"C{r}:E{r}", c => c.Align = HorizontalAlign.Right); }
        Section(5, "Income");
        var inc = new (string, double, double)[] { ("Salary", 4200, 4200), ("Freelance", 600, 740), ("Other income", 150, 90) };
        for (var i = 0; i < inc.Length; i++) { var r = 6 + i; s.V($"B{r}", inc[i].Item1); s.V($"C{r}", inc[i].Item2); s.V($"D{r}", inc[i].Item3); s.F($"E{r}", $"D{r}-C{r}"); }
        s.V("B9", "Total income"); s.F("C9", "SUM(C6:C8)"); s.F("D9", "SUM(D6:D8)"); s.F("E9", "D9-C9");
        Section(11, "Expenses");
        var exp = new (string, double, double)[] { ("Rent", 1450, 1450), ("Utilities", 220, 247), ("Groceries", 520, 561), ("Transport", 180, 164), ("Insurance", 160, 160), ("Dining out", 200, 238), ("Subscriptions", 60, 71), ("Health", 90, 40), ("Leisure", 150, 112) };
        for (var i = 0; i < exp.Length; i++) { var r = 12 + i; s.V($"B{r}", exp[i].Item1); s.V($"C{r}", exp[i].Item2); s.V($"D{r}", exp[i].Item3); s.F($"E{r}", $"C{r}-D{r}"); }
        s.V("B21", "Total expenses"); s.F("C21", "SUM(C12:C20)"); s.F("D21", "SUM(D12:D20)"); s.F("E21", "C21-D21");
        s.V("B23", "Net savings"); s.F("C23", "C9-C21"); s.F("D23", "D9-D21"); s.F("E23", "D23-C23");
        s.V("B24", "Savings rate"); s.F("C24", "C23/C9"); s.F("D24", "D23/D9"); s.S("C24:D24", c => { c.Format = NumberFormatKind.Percent; c.Decimals = 1; });
        Money(s, "C6:E9"); Money(s, "C12:E21"); Money(s, "C23:E23");
        foreach (var r in new[] { "C6:D8", "C12:D20" }) s.S(r, c => c.FontColor = "#2B64B8");
        Underline(s, "B6:E8"); Underline(s, "B12:E20");
        foreach (var r in new[] { "B9:E9", "B21:E21" }) s.S(r, c => { c.Bold = true; c.Fill = "#F6F1E4"; c.LineTop = new CellBorderSide { Color = "#C9A04A" }; });
        s.S("B23:E24", c => { c.Bold = true; c.FontColor = "#1F2A44"; }); s.S("B23:E23", c => { c.FontSize = 13; c.Fill = "#E9F3EC"; });
        s.W.Charts.Add(new SheetChart { Title = "Budget vs actual — expenses", Kind = ChartKind.Column, Ranges = ["B11:D20"], Column = 6, Row = 4, Width = 520, Height = 300 });
        e.Recalculate(); return e;
    }

    private static CalcEngine Sales()
    {
        var e = NewEngine("Sales", out var s);
        foreach (var (col, w) in new[] { (0, 24), (1, 120), (2, 100), (3, 100), (4, 100), (5, 110), (6, 90) }) s.Width(col, w);
        Title(s, "Sales report 2025", "Units sold by product line, with totals and month-over-month growth.");
        foreach (var (a, t) in new[] { ("B5", "Month"), ("C5", "Hardware"), ("D5", "Software"), ("E5", "Services"), ("F5", "Total"), ("G5", "Growth") }) s.V(a, t);
        Head(s, "B5:G5"); s.S("C5:G5", c => c.Align = HorizontalAlign.Right);
        var months = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
        var hw = new[] { 420, 435, 470, 455, 490, 520, 505, 540, 575, 590, 640, 710 }; var sw = new[] { 310, 330, 345, 372, 380, 410, 428, 455, 470, 498, 520, 560 }; var sv = new[] { 150, 160, 158, 175, 190, 205, 214, 220, 238, 251, 262, 280 };
        for (var i = 0; i < 12; i++)
        {
            var r = 6 + i; s.V($"B{r}", months[i]); s.V($"C{r}", hw[i]); s.V($"D{r}", sw[i]); s.V($"E{r}", sv[i]); s.F($"F{r}", $"SUM(C{r}:E{r})");
            if (i > 0) s.F($"G{r}", $"F{r}/F{r - 1}-1");
        }
        s.V("B18", "Total"); foreach (var c in "CDEF") s.F($"{c}18", $"SUM({c}6:{c}17)"); s.F("G18", "F17/F6-1");
        s.V("B19", "Average"); foreach (var c in "CDEF") s.F($"{c}19", $"AVERAGE({c}6:{c}17)");
        s.S("C6:F19", c => { c.Format = NumberFormatKind.Number; c.Decimals = 0; });
        s.S("G6:G18", c => { c.Format = NumberFormatKind.Percent; c.Decimals = 1; c.FontColor = "#2F7A5C"; });
        Underline(s, "B6:G17");
        s.S("B18:G18", c => { c.Bold = true; c.Fill = "#F6F1E4"; c.LineTop = new CellBorderSide { Width = 2, Color = "#C9A04A" }; });
        s.S("B19:G19", c => { c.Italic = true; c.FontColor = "#6B6455"; });
        s.W.FrozenRows = 5;
        s.W.Charts.Add(new SheetChart { Title = "Units sold by product line", Kind = ChartKind.StackedColumn, Ranges = ["B5:E17"], Column = 8, Row = 4, Width = 560, Height = 300 });
        s.W.Charts.Add(new SheetChart { Title = "Total units per month", Kind = ChartKind.Line, Ranges = ["B5:B17", "F5:F17"], Column = 8, Row = 20, Width = 560, Height = 260, Legend = false });
        e.Recalculate(); return e;
    }

    private static void Look(Sh s, string range, string style, bool total = false, bool firstCol = false) =>
        TableStyles.Apply(s.W, CellRange.FromA1(range), TableStyles.Find(style)!, new TableStyleOptions { TotalRow = total, FirstColumnBold = firstCol });

    private static string WithoutTotal(CellRange r) => new CellRange(r.TopLeft, new CellAddress(r.BottomRight.Row - 1, r.BottomRight.Column)).ToA1();

    private static CalcEngine PivotSales()
    {
        var e = NewEngine("Sales data", out var s);
        foreach (var (col, w) in new[] { (0, 24), (1, 100), (2, 100), (3, 80), (4, 80), (5, 100), (6, 30), (7, 110), (8, 100), (9, 100), (10, 100), (11, 110) }) s.Width(col, w);
        Title(s, "Sales analysis", "Source data on the left; both PivotTables update with Data > Refresh PivotTables.");
        foreach (var (a, t) in new[] { ("B5", "Region"), ("C5", "Product"), ("D5", "Quarter"), ("E5", "Units"), ("F5", "Revenue") }) s.V(a, t);
        var regions = new[] { "North", "South", "East", "West" };
        var products = new[] { "Hardware", "Software", "Services" };
        var price = new[] { 480.0, 220.0, 150.0 };
        var row = 6;
        for (var q = 1; q <= 2; q++)
            for (var r = 0; r < regions.Length; r++)
                for (var p = 0; p < products.Length; p++)
                {
                    var units = 20 + ((r * 7 + p * 11 + q * 5) * 13) % 55;
                    s.V($"B{row}", regions[r]); s.V($"C{row}", products[p]); s.V($"D{row}", "Q" + q); s.V($"E{row}", units); s.F($"F{row}", $"E{row}*{price[p]}");
                    row++;
                }
        Look(s, $"B5:F{row - 1}", "blue");
        s.S($"F6:F{row - 1}", c => { c.Format = NumberFormatKind.Currency; c.Currency = "$"; c.Decimals = 0; });
        e.Recalculate();
        s.V("H4", "Revenue by region and product"); s.S("H4", c => { c.Bold = true; c.FontColor = "#1F2A44"; });
        var p1 = PivotTables.Create(e, "Sales data", new PivotDefinition { Source = CellRange.FromA1($"B5:F{row - 1}"), RowField = 0, ColumnField = 1, ValueField = 4, Target = CellAddress.FromA1("H5"), StyleId = "orange" });
        s.V("H13", "Revenue by region"); s.S("H13", c => { c.Bold = true; c.FontColor = "#1F2A44"; });
        var p2 = PivotTables.Create(e, "Sales data", new PivotDefinition { Source = CellRange.FromA1($"B5:F{row - 1}"), RowField = 0, ValueField = 4, Target = CellAddress.FromA1("H14"), StyleId = "green" });
        s.S($"I14:L{p1.BottomRight.Row + 1}", c => { c.Format = NumberFormatKind.Currency; c.Currency = "$"; c.Decimals = 0; });
        s.W.Charts.Add(new SheetChart { Title = "Revenue by region", Kind = ChartKind.Column, Ranges = [WithoutTotal(p2)], Column = 10, Row = 12, Width = 460, Height = 280, Legend = false });
        s.W.FrozenRows = 5;
        e.Recalculate(); return e;
    }

    private static CalcEngine KpiSheet()
    {
        var e = NewEngine("KPI", out var s);
        foreach (var (col, w) in new[] { (0, 24), (1, 90), (2, 110), (3, 110), (4, 90), (5, 100) }) s.Width(col, w);
        Title(s, "KPI dashboard 2025", "Monthly revenue against target, with margin on a second axis and a revenue trendline.");
        foreach (var (a, t) in new[] { ("B5", "Month"), ("C5", "Revenue"), ("D5", "Target"), ("E5", "Margin"), ("F5", "vs target") }) s.V(a, t);
        var months = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
        var rev = new[] { 182000, 191500, 205200, 198400, 221800, 236500, 229700, 248300, 262900, 271400, 289600, 318200 };
        var mar = new[] { 0.184, 0.191, 0.203, 0.197, 0.212, 0.219, 0.214, 0.226, 0.231, 0.236, 0.241, 0.252 };
        for (var i = 0; i < 12; i++)
        {
            var r = 6 + i;
            s.V($"B{r}", months[i]); s.V($"C{r}", rev[i]); s.V($"D{r}", 180000 + i * 9000); s.V($"E{r}", mar[i]); s.F($"F{r}", $"C{r}/D{r}-1");
        }
        s.V("B18", "Total"); s.F("C18", "SUM(C6:C17)"); s.F("D18", "SUM(D6:D17)"); s.F("E18", "AVERAGE(E6:E17)"); s.F("F18", "C18/D18-1");
        Look(s, "B5:F18", "teal", total: true);
        s.S("C6:D18", c => { c.Format = NumberFormatKind.Currency; c.Currency = "$"; c.Decimals = 0; });
        s.S("E6:F18", c => { c.Format = NumberFormatKind.Percent; c.Decimals = 1; });
        s.W.Charts.Add(new SheetChart { Title = "Revenue and margin", Kind = ChartKind.Column, Ranges = ["B5:C17", "E5:E17"], SecondarySeries = [1], Column = 7, Row = 4, Width = 520, Height = 290 });
        s.W.Charts.Add(new SheetChart { Title = "Revenue trend", Kind = ChartKind.Line, Ranges = ["B5:C17"], Trendline = TrendlineKind.Linear, Column = 7, Row = 20, Width = 520, Height = 260, Legend = false });
        s.W.FrozenRows = 5;
        e.Recalculate(); return e;
    }

    private static CalcEngine Inventory()
    {
        var e = NewEngine("Inventory", out var s);
        foreach (var (col, w) in new[] { (0, 24), (1, 180), (2, 110), (3, 70), (4, 90), (5, 90), (6, 100), (7, 90), (8, 30), (9, 110), (10, 100) }) s.Width(col, w);
        Title(s, "Inventory", "Stock value is calculated; items at or below the reorder level are flagged.");
        foreach (var (a, t) in new[] { ("B5", "Item"), ("C5", "Category"), ("D5", "Stock"), ("E5", "Reorder at"), ("F5", "Unit cost"), ("G5", "Value"), ("H5", "Status") }) s.V(a, t);
        var items = new (string, string, int, int, double)[]
        {
            ("Laptop 14\"", "Computers", 18, 8, 820), ("Desktop tower", "Computers", 6, 6, 640), ("27\" monitor", "Displays", 24, 10, 210), ("Docking station", "Accessories", 12, 10, 135),
            ("Wireless mouse", "Accessories", 64, 25, 22), ("Mechanical keyboard", "Accessories", 9, 15, 78), ("Webcam HD", "Accessories", 31, 12, 45), ("Laser printer", "Printers", 5, 4, 310),
            ("Toner cartridge", "Printers", 14, 15, 68), ("Network switch", "Network", 7, 5, 190), ("Wi-Fi access point", "Network", 11, 6, 150), ("Patch cable 2 m", "Network", 120, 60, 4),
        };
        for (var i = 0; i < items.Length; i++)
        {
            var r = 6 + i;
            s.V($"B{r}", items[i].Item1); s.V($"C{r}", items[i].Item2); s.V($"D{r}", items[i].Item3); s.V($"E{r}", items[i].Item4); s.V($"F{r}", items[i].Item5);
            s.F($"G{r}", $"D{r}*F{r}"); s.F($"H{r}", $"IF(D{r}<=E{r},\"Reorder\",\"OK\")");
        }
        var last = 5 + items.Length;
        s.V($"B{last + 1}", "Total"); s.F($"G{last + 1}", $"SUM(G6:G{last})");
        Look(s, $"B5:H{last + 1}", "orange", total: true);
        s.S($"F6:G{last + 1}", c => { c.Format = NumberFormatKind.Currency; c.Currency = "$"; c.Decimals = 0; });
        s.S($"H6:H{last}", c => c.Align = HorizontalAlign.Center);
        e.Recalculate();
        s.V("J4", "Stock value by category"); s.S("J4", c => { c.Bold = true; c.FontColor = "#1F2A44"; });
        var pv = PivotTables.Create(e, "Inventory", new PivotDefinition { Source = CellRange.FromA1($"B5:H{last}"), RowField = 1, ValueField = 5, Target = CellAddress.FromA1("J5"), StyleId = "teal" });
        s.S($"K6:K{pv.BottomRight.Row + 1}", c => { c.Format = NumberFormatKind.Currency; c.Currency = "$"; c.Decimals = 0; });
        s.W.Charts.Add(new SheetChart { Title = "Stock value by category", Kind = ChartKind.Donut, Ranges = [WithoutTotal(pv)], Column = 9, Row = 12, Width = 420, Height = 280 });
        s.W.FrozenRows = 5;
        e.Recalculate(); return e;
    }

    private static CalcEngine Tasks()
    {
        var e = NewEngine("Tasks", out var s);
        foreach (var (col, w) in new[] { (0, 24), (1, 240), (2, 100), (3, 100), (4, 90), (5, 70), (6, 30), (7, 110), (8, 90) }) s.Width(col, w);
        Title(s, "Task tracker", "Update the status; the PivotTables count tasks and sum hours per person.");
        foreach (var (a, t) in new[] { ("B5", "Task"), ("C5", "Owner"), ("D5", "Status"), ("E5", "Due"), ("F5", "Hours") }) s.V(a, t);
        var tasks = new (string, string, string, string, int)[]
        {
            ("Define scope and goals", "Anna", "Done", "Mar 03", 6), ("Collect requirements", "Marco", "Done", "Mar 07", 14), ("Design the data model", "Anna", "Done", "Mar 12", 18),
            ("Build the prototype", "Luca", "In progress", "Mar 21", 40), ("Prepare test data", "Marco", "In progress", "Mar 24", 12), ("Write user documentation", "Sofia", "In progress", "Mar 28", 20),
            ("Review with stakeholders", "Anna", "Not started", "Apr 02", 8), ("Fix review findings", "Luca", "Not started", "Apr 09", 24), ("Train the team", "Sofia", "Not started", "Apr 14", 16),
            ("Go-live checklist", "Marco", "Blocked", "Apr 18", 10), ("Launch", "Anna", "Not started", "Apr 22", 4),
        };
        for (var i = 0; i < tasks.Length; i++)
        {
            var r = 6 + i;
            s.V($"B{r}", tasks[i].Item1); s.V($"C{r}", tasks[i].Item2); s.V($"D{r}", tasks[i].Item3); s.V($"E{r}", tasks[i].Item4); s.V($"F{r}", tasks[i].Item5);
        }
        var last = 5 + tasks.Length;
        Look(s, $"B5:F{last}", "dark");
        s.S($"E6:F{last}", c => c.Align = HorizontalAlign.Right);
        s.V("H4", "Tasks by status"); s.S("H4", c => { c.Bold = true; c.FontColor = "#1F2A44"; });
        var byStatus = PivotTables.Create(e, "Tasks", new PivotDefinition { Source = CellRange.FromA1($"B5:F{last}"), RowField = 2, ValueField = 4, Aggregate = PivotAggregate.Count, Target = CellAddress.FromA1("H5"), StyleId = "minimal" });
        s.V("H13", "Hours by owner"); s.S("H13", c => { c.Bold = true; c.FontColor = "#1F2A44"; });
        PivotTables.Create(e, "Tasks", new PivotDefinition { Source = CellRange.FromA1($"B5:F{last}"), RowField = 1, ValueField = 4, Target = CellAddress.FromA1("H14"), StyleId = "blue" });
        s.W.Charts.Add(new SheetChart { Title = "Tasks by status", Kind = ChartKind.Pie, Ranges = [WithoutTotal(byStatus)], Column = 10, Row = 4, Width = 400, Height = 260 });
        s.W.FrozenRows = 5;
        e.Recalculate(); return e;
    }

    private static CalcEngine Loan()
    {
        var e = NewEngine("Loan", out var s);
        foreach (var (col, w) in new[] { (0, 24), (1, 190), (2, 130), (3, 130), (4, 130), (5, 130) }) s.Width(col, w);
        Title(s, "Loan calculator", "Change the blue inputs; the payment and schedule update automatically.");
        s.V("B5", "Loan amount"); s.V("C5", 250000); s.V("B6", "Annual interest rate"); s.V("C6", 0.0575); s.V("B7", "Term (years)"); s.V("C7", 30);
        s.S("C5:C7", c => { c.FontColor = "#2B64B8"; c.Bold = true; c.Fill = "#F4F8FD"; });
        s.S("C5", c => { c.Format = NumberFormatKind.Currency; c.Currency = "$"; c.Decimals = 0; }); s.S("C6", c => { c.Format = NumberFormatKind.Percent; c.Decimals = 2; });
        s.V("E5", "Monthly payment"); s.F("F5", "PMT(C6/12,C7*12,-C5)"); s.V("E6", "Total paid"); s.F("F6", "F5*C7*12"); s.V("E7", "Total interest"); s.F("F7", "F6-C5");
        Money(s, "F5:F7"); s.S("E5:E7", c => { c.Align = HorizontalAlign.Right; c.FontColor = "#6B6455"; }); s.S("F5", c => { c.Bold = true; c.FontSize = 15; c.FontColor = "#9C7434"; });
        foreach (var (a, t) in new[] { ("B9", "Year"), ("C9", "Payments"), ("D9", "Principal paid"), ("E9", "Interest paid"), ("F9", "Remaining balance") }) s.V(a, t);
        Head(s, "B9:F9"); s.S("C9:F9", c => c.Align = HorizontalAlign.Right);
        for (var y = 1; y <= 30; y++)
        {
            var r = 9 + y; s.V($"B{r}", y);
            s.F($"C{r}", $"IF(B{r}<=C7,F5*12,0)");
            s.F($"D{r}", $"IF(B{r}<=C7,-CUMPRINC(C6/12,C7*12,C5,{(y - 1) * 12 + 1},{y * 12},0),0)");
            s.F($"E{r}", $"C{r}-D{r}");
            s.F($"F{r}", $"IF(B{r}<=C7,C5-SUM(D10:D{r}),0)");
        }
        Money(s, "C10:F39"); s.S("B10:B39", c => c.Align = HorizontalAlign.Left); Underline(s, "B10:F39");
        s.W.Charts.Add(new SheetChart { Title = "Remaining balance by year", Kind = ChartKind.Area, Ranges = ["B9:B39", "F9:F39"], Column = 7, Row = 4, Width = 520, Height = 300, Legend = false });
        e.Recalculate(); return e;
    }

    // ── Diagramma ───────────────────────────────────────────────

    private const string OrgChart = "flowchart TD\n" +
        "    CEO[\"Chief Executive Officer<br/>Alexandra Morgan\"]\n" +
        "    CEO --> CFO[\"Chief Financial Officer\"]\n    CEO --> COO[\"Chief Operating Officer\"]\n    CEO --> CTO[\"Chief Technology Officer\"]\n    CEO --> CMO[\"Chief Marketing Officer\"]\n" +
        "    CFO --> FIN[\"Finance & Accounting\"]\n    CFO --> LEG[\"Legal & Compliance\"]\n    COO --> OPS[\"Operations\"]\n    COO --> HR[\"People & Culture\"]\n" +
        "    CTO --> ENG[\"Engineering\"]\n    CTO --> DATA[\"Data & Analytics\"]\n    CMO --> BRAND[\"Brand & Communications\"]\n    CMO --> GROW[\"Growth & Sales\"]\n";

    private static Stilo.Diagrams.Models.DPage OrgChartPage()
    {
        var page = new Stilo.Diagrams.Models.DPage { Name = "Organization chart", Width = 1420, Height = 640 };
        Stilo.Diagrams.Models.DShape Add(string text, double x, double y, double w, double h, string fill, string stroke, string color, double fs, bool bold)
        {
            var s = new Stilo.Diagrams.Models.DShape { Kind = "round", X = x, Y = y, W = w, H = h, Text = text, Fill = fill, Stroke = stroke, SW = 1.6, Color = color, FS = fs, Bold = bold, Shadow = true, Z = page.Shapes.Count };
            page.Shapes.Add(s); return s;
        }
        void Link(Stilo.Diagrams.Models.DShape a, Stilo.Diagrams.Models.DShape b) => page.Conns.Add(new Stilo.Diagrams.Models.DConn { From = a.Id, To = b.Id, Style = "elbow", Color = "#C9A04A", Width = 2, EndArrow = "none" });
        var ceo = Add("Alexandra Morgan\nChief Executive Officer", 560, 30, 300, 84, "#1F2A44", "#1F2A44", "#FFFFFF", 16, true);
        var execs = new[] { ("Chief Financial Officer", "Daniel Whitmore"), ("Chief Operating Officer", "Priya Natarajan"), ("Chief Technology Officer", "Marcus Lindqvist"), ("Chief Marketing Officer", "Sofia Alvarez") };
        var depts = new[] { "Finance & Accounting", "Legal & Compliance", "Operations", "People & Culture", "Engineering", "Data & Analytics", "Brand & Communications", "Growth & Sales" };
        for (var i = 0; i < 4; i++)
        {
            var x = 40 + i * 340;
            var e = Add(execs[i].Item2 + "\n" + execs[i].Item1, x + 60 + 0, 230, 240, 76, "#F6F1E4", "#C9A04A", "#1F2A44", 14, true); Link(ceo, e);
            for (var k = 0; k < 2; k++) { var d = Add(depts[i * 2 + k], x + k * 160, 430, 150, 70, "#FFFFFF", "#B9BCC3", "#2A2418", 13, false); Link(e, d); }
        }
        return page;
    }

    // ── Presentazione ───────────────────────────────────────────

    private static readonly Rgba CNavy = Rgba.FromHex("1F2A44"), CGold = Rgba.FromHex("C9A04A"), CCream = Rgba.FromHex("F6F1E4"), CInk = Rgba.FromHex("2A2418"), CGrey = Rgba.FromHex("6B6455"), CWhite = Rgba.White;

    private static Fill Solid(Rgba c) => Fill.Solid(ColorRef.Rgb(c));

    private static Shape Box(string name, double x, double y, double w, double h, Fill fill, string preset = "rect") => new()
    {
        Name = name, Kind = ShapeKindType.Shape, Geom = new Geom { PresetName = preset }, Xfrm = Xfrm.New(x, y, w, h), Fill = fill, Line = Line.None,
    };

    private static Shape Txt(string name, double x, double y, double w, double h, string text, double size, Rgba color, bool bold = false, Align align = Align.Left, Anchor anchor = Anchor.Top, string? font = null)
    {
        var body = new TextBody { Body = new BodyProps { Anchor = anchor } };
        foreach (var line in text.Split('\n'))
            body.Paragraphs.Add(new Paragraph { Props = new ParaProps { Align = align, Bullet = new Bullet { Kind = BulletKind.BuNone } }, Runs = { new Run { Text = line, Props = new RunProps { Size = size, Bold = bold, Fill = ColorRef.Rgb(color), Font = font } } } });
        return new Shape { Name = name, Kind = ShapeKindType.Shape, Geom = new Geom { PresetName = "rect" }, Xfrm = Xfrm.New(x, y, w, h), Fill = Fill.None, Line = Line.None, Text = body };
    }

    /// <summary>Presentazione costruita da dati (titolo, sottotitolo, diapositive con titolo ed elenco) con lo stile del modello Stilo.</summary>
    public static Stilo.Presentation.Models.Presentation BuildDeck(string title, string subtitle, IEnumerable<DeckSlide> slides)
    {
        var pres = new Stilo.Presentation.Models.Presentation { SlideSize = new Size(960, 540), NextId = 2 };
        var master = DefaultTemplate.CreateMaster(); master.Name = "Stilo Gold"; master.Theme.Name = "Stilo Gold";
        pres.Masters.Add(master);
        pres.NextId = 1000; var layouts = master.Layouts; uint sid = 256;
        Slide Add(Rgba bg) { var s = DefaultTemplate.NewSlide(pres, layouts[0], sid++); s.Shapes.Clear(); s.Background = new Background { Fill = Solid(bg) }; pres.Slides.Add(s); return s; }
        Shape Put(Slide s, Shape sh) { sh.Id = new ShapeId(pres.NextId++); s.Shapes.Add(sh); return sh; }

        var s1 = Add(CNavy);
        Put(s1, Box("Gold band", 0, 0, 24, 540, Solid(CGold)));
        Put(s1, Box("Decor", 560, -120, 520, 520, Solid(Rgba.FromHex("27345A")), "ellipse"));
        Put(s1, Txt("Title", 80, 170, 760, 140, title, 44, CWhite, true, anchor: Anchor.Bottom));
        if (!string.IsNullOrWhiteSpace(subtitle)) Put(s1, Txt("Subtitle", 80, 330, 760, 60, subtitle, 20, Rgba.FromHex("E3C06B")));
        foreach (var d in slides)
        {
            var s = Add(CCream);
            Put(s, Box("Gold band", 0, 0, 960, 8, Solid(CGold)));
            Put(s, Txt("Title", 60, 36, 840, 70, d.Title, 32, CNavy, true, anchor: Anchor.Middle));
            var bullets = d.Bullets.Where(b => !string.IsNullOrWhiteSpace(b)).ToArray();
            if (bullets.Length > 0) Put(s, Txt("Body", 70, 130, 820, 360, string.Join("\n", bullets.Select(b => "•  " + b)), bullets.Length > 6 ? 20 : 24, CInk));
        }
        return pres;
    }

    public sealed record DeckSlide(string Title, string[] Bullets);

    private static Stilo.Presentation.Models.Presentation Deck()
    {
        var pres = new Stilo.Presentation.Models.Presentation { SlideSize = new Size(960, 540), NextId = 2 };
        var master = DefaultTemplate.CreateMaster(); master.Name = "Stilo Gold"; master.Theme.Name = "Stilo Gold";
        master.Theme.Colors = new ColorScheme("Stilo Gold", CWhite, CInk, CCream, CNavy, CGold, Rgba.FromHex("1F2A44"), Rgba.FromHex("2F7A5C"), Rgba.FromHex("B4602A"), Rgba.FromHex("6D3FD6"), Rgba.FromHex("A33A3A"), CGold, CNavy);
        pres.Masters.Add(master);
        pres.NextId = 1000; var layouts = master.Layouts; uint sid = 256;
        Slide Add(Rgba bg) { var s = DefaultTemplate.NewSlide(pres, layouts[0], sid++); s.Shapes.Clear(); s.Background = new Background { Fill = Solid(bg) }; pres.Slides.Add(s); return s; }
        Shape Put(Slide s, Shape sh) { sh.Id = new ShapeId(pres.NextId++); s.Shapes.Add(sh); return sh; }

        // 1. Title
        var s1 = Add(CNavy);
        Put(s1, Box("Gold band", 0, 0, 24, 540, Solid(CGold)));
        Put(s1, Box("Decor", 560, -120, 520, 520, Solid(Rgba.FromHex("27345A")), "ellipse"));
        Put(s1, Box("Decor 2", 700, 250, 320, 320, Solid(Rgba.FromHex("2F3F6B")), "ellipse"));
        Put(s1, Txt("Kicker", 80, 150, 600, 24, "QUARTERLY BUSINESS REVIEW", 14, Rgba.FromHex("E3C06B"), true));
        Put(s1, Txt("Title", 80, 185, 700, 150, "Growing together,\nstep by step", 52, CWhite, false, Align.Left, Anchor.Top, "Georgia"));
        Put(s1, Box("Rule", 82, 360, 90, 4, Solid(CGold)));
        Put(s1, Txt("Subtitle", 80, 380, 600, 50, "Q4 2025 results and priorities for 2026\nNorthwind & Partners", 16, Rgba.FromHex("D9DDE8")));

        // 2. Agenda
        var s2 = Add(CCream);
        Put(s2, Box("Side", 0, 0, 300, 540, Solid(CNavy)));
        Put(s2, Txt("Title", 40, 60, 230, 120, "Today's\nagenda", 40, CWhite, false, Align.Left, Anchor.Top, "Georgia"));
        Put(s2, Box("Rule", 42, 190, 70, 4, Solid(CGold)));
        string[] heads = { "Highlights of the year", "Results by business unit", "Customers and markets", "Priorities for 2026", "Questions and next steps" };
        for (var i = 0; i < heads.Length; i++)
        {
            Put(s2, Txt("N" + i, 350, 70 + i * 82, 80, 60, (i + 1).ToString("00"), 36, CGold, true, Align.Left, Anchor.Middle, "Georgia"));
            Put(s2, Txt("T" + i, 440, 70 + i * 82, 460, 60, heads[i], 22, CInk, false, Align.Left, Anchor.Middle));
            if (i < heads.Length - 1) Put(s2, Box("L" + i, 350, 134 + i * 82, 550, 1, Solid(Rgba.FromHex("E0D5B8"))));
        }

        // 3. KPI
        var s3 = Add(CWhite);
        Put(s3, Txt("Title", 60, 40, 840, 60, "A year of disciplined growth", 34, CNavy, false, Align.Left, Anchor.Top, "Georgia"));
        Put(s3, Box("Rule", 62, 104, 90, 4, Solid(CGold)));
        string[] kv = { "$48.2M", "+14%", "21.4%", "94%" }, kl = { "Revenue in 2025", "Year-over-year growth", "Operating margin", "Customer retention" }, kd = { "up from $42.2M", "all three units in double digits", "+2.1 points on 2024", "an all-time high" };
        for (var i = 0; i < 4; i++)
        {
            var x = 60 + i * 215;
            Put(s3, Box("Card" + i, x, 150, 195, 230, Solid(CCream), "roundRect"));
            Put(s3, Box("Top" + i, x, 150, 195, 6, Solid(CGold)));
            Put(s3, Txt("V" + i, x, 190, 195, 70, kv[i], 40, CNavy, false, Align.Center, Anchor.Middle, "Georgia"));
            Put(s3, Txt("L" + i, x + 10, 270, 175, 30, kl[i], 15, CInk, true, Align.Center));
            Put(s3, Txt("D" + i, x + 12, 305, 171, 50, kd[i], 12.5, CGrey, false, Align.Center));
        }
        Put(s3, Txt("Note", 60, 415, 840, 60, "Growth was broad-based and margin expansion came from delivery automation — not from cutting service levels.", 16, CGrey));

        // 4. Roadmap
        var s4 = Add(CWhite);
        Put(s4, Txt("Title", 60, 40, 840, 60, "Priorities for 2026", 34, CNavy, false, Align.Left, Anchor.Top, "Georgia"));
        Put(s4, Box("Rule", 62, 104, 90, 4, Solid(CGold)));
        Put(s4, Box("Line", 80, 270, 800, 3, Solid(Rgba.FromHex("E0D5B8"))));
        string[] qt = { "Launch the data platform", "Open the second delivery center", "Reduce client concentration", "Reach a 23% margin" }, qd = { "Pilot with 10 advisory accounts", "Hire the first 40 specialists", "Top five clients below 33% of revenue", "Full-year review and 2027 plan" };
        for (var i = 0; i < 4; i++)
        {
            var x = 80 + i * 230;
            Put(s4, Box("Dot" + i, x - 14, 257, 30, 30, Solid(i == 0 ? CGold : CNavy), "ellipse"));
            Put(s4, Txt("Q" + i, x - 14, 257, 30, 30, (i + 1).ToString(), 14, CWhite, true, Align.Center, Anchor.Middle));
            Put(s4, Txt("QL" + i, x - 14, 200, 200, 40, "Q" + (i + 1) + " 2026", 18, CGold, true, Align.Left, Anchor.Bottom, "Georgia"));
            Put(s4, Txt("QT" + i, x - 14, 310, 205, 60, qt[i], 17, CNavy, true));
            Put(s4, Txt("QD" + i, x - 14, 375, 205, 70, qd[i], 13, CGrey));
        }

        // 5. Closing
        var s5 = Add(CNavy);
        Put(s5, Box("Gold band", 936, 0, 24, 540, Solid(CGold)));
        Put(s5, Box("Decor", -140, 280, 420, 420, Solid(Rgba.FromHex("27345A")), "ellipse"));
        Put(s5, Txt("Title", 80, 170, 760, 100, "Thank you", 60, CWhite, false, Align.Left, Anchor.Top, "Georgia"));
        Put(s5, Box("Rule", 82, 290, 90, 4, Solid(CGold)));
        Put(s5, Txt("Contact", 80, 312, 700, 90, "Questions and next steps\nhello@northwind.example  ·  +1 (415) 555-0142", 18, Rgba.FromHex("D9DDE8")));
        return pres;
    }
}

/// <summary>Una competenza con un livello da 0 a 5.</summary>
public sealed record CvSkill(string Name, int Level);
/// <summary>Un titolo di studio.</summary>
public sealed record CvEducation(string Title, string School, string When);
/// <summary>Un'esperienza di lavoro con i suoi punti.</summary>
public sealed record CvJob(string Role, string Company, string When, string[] Bullets);

/// <summary>I titoli delle sezioni del curriculum nella lingua scelta.</summary>
public sealed record CvLabels(string Contact, string Skills, string Languages, string Education, string Profile, string Experience, string Extra)
{
    public static CvLabels For(string? lang) => (lang ?? "en").ToLowerInvariant()[..Math.Min(2, (lang ?? "en").Length)] switch
    {
        "it" => new("Contatti", "Competenze", "Lingue", "Formazione", "Profilo", "Esperienza", "Altro"),
        "fr" => new("Contact", "Compétences", "Langues", "Formation", "Profil", "Expérience", "Divers"),
        "de" => new("Kontakt", "Kenntnisse", "Sprachen", "Ausbildung", "Profil", "Berufserfahrung", "Weiteres"),
        "es" => new("Contacto", "Competencias", "Idiomas", "Formación", "Perfil", "Experiencia", "Otros"),
        "pt" => new("Contacto", "Competências", "Idiomas", "Formação", "Perfil", "Experiência", "Outros"),
        _ => new("Contact", "Skills", "Languages", "Education", "Profile", "Experience", "Other"),
    };
}

/// <summary>I dati di un curriculum, da cui <see cref="TemplateFactory.BuildCv"/> costruisce la pagina.</summary>
public sealed record CvData(string Name, string Headline, string[] Contacts, string Profile, CvSkill[] Skills, string[] Languages,
    CvEducation[] Education, CvJob[] Jobs, string Extra, CvLabels Labels);
