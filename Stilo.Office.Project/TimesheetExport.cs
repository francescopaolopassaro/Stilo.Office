using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Stilo.Office.Project;

/// <summary>The consuntivo of a month in several formats: Excel, CSV, HTML (printable), Markdown and JSON.</summary>
public static class TimesheetExport
{
    public static readonly (string Id, string Extension)[] Formats = [("xlsx", ".xlsx"), ("csv", ".csv"), ("html", ".html"), ("md", ".md"), ("json", ".json")];

    private static string[] Head(TsReport r, ExcelExport.Translate t) =>
        [t("x.person"), t("x.project"), t("x.task"), .. Enumerable.Range(1, r.Days).Select(i => i.ToString()), t("x.plannedHours"), t("x.actualHours"), t("x.variance"), t("x.cost")];

    private static List<object?[]> Rows(TsReport r, ExcelExport.Translate t)
    {
        var rows = new List<object?[]>();
        foreach (var l in r.Lines)
            rows.Add([l.Resource.Name, r.ProjectName, l.Task.Name, .. l.Actual.Select(h => h > 0 ? (object?)h : null), l.PlannedTotal, l.ActualTotal, l.Variance, l.Cost]);
        var totals = r.DayTotals();
        rows.Add([t("x.total"), "", "", .. totals.Select(h => h > 0 ? (object?)h : null), r.PlannedTotal, r.ActualTotal, r.ActualTotal - r.PlannedTotal, r.Cost]);
        return rows;
    }

    private static string Month(TsReport r) => new DateTime(r.Year, r.Month, 1).ToString("MMMM yyyy", CultureInfo.CurrentCulture);

    private static string Num(object? v) => v switch { null => "", double d => d.ToString("0.##", CultureInfo.CurrentCulture), _ => v.ToString() ?? "" };

    public static byte[] ToXlsx(TsReport r, ExcelExport.Translate t)
    {
        var sheets = new List<ExcelExport.Sheet>();
        var main = new ExcelExport.Sheet(t("x.timesheet") + " " + r.Year + "-" + r.Month.ToString("00"), Head(r, t), Rows(r, t));
        sheets.Add(main);
        var sum = new ExcelExport.Sheet(t("x.summary"), [t("x.person"), t("x.plannedHours"), t("x.actualHours"), t("x.variance"), t("x.cost")], new());
        foreach (var g in r.Lines.GroupBy(l => l.Resource.Id))
            sum.Rows.Add([g.First().Resource.Name, g.Sum(l => l.PlannedTotal), g.Sum(l => l.ActualTotal), g.Sum(l => l.Variance), g.Sum(l => l.Cost)]);
        sheets.Add(sum);
        using var ms = new MemoryStream();
        ExcelExport.WriteBook(sheets, Currencies.Find(r.Currency).Symbol, ms, t);
        return ms.ToArray();
    }

    public static string ToCsv(TsReport r, ExcelExport.Translate t)
    {
        var sb = new StringBuilder();
        static string Q(string s) => s.IndexOfAny([';', '"', '\n']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        sb.AppendLine(string.Join(";", Head(r, t).Select(Q)));
        foreach (var row in Rows(r, t)) sb.AppendLine(string.Join(";", row.Select(v => Q(Num(v)))));
        return sb.ToString();
    }

    public static string ToMarkdown(TsReport r, ExcelExport.Translate t)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# " + t("x.timesheet") + " – " + Month(r)).AppendLine();
        var head = new[] { t("x.person"), t("x.task"), t("x.plannedHours"), t("x.actualHours"), t("x.variance"), t("x.cost") };
        sb.AppendLine("| " + string.Join(" | ", head) + " |").AppendLine("|" + string.Concat(head.Select(_ => " --- |")));
        foreach (var l in r.Lines) sb.AppendLine($"| {l.Resource.Name} | {l.Task.Name} | {Num(l.PlannedTotal)} | {Num(l.ActualTotal)} | {Num(l.Variance)} | {Currencies.Format(l.Cost, r.Currency, 2)} |");
        sb.AppendLine($"| **{t("x.total")}** | | **{Num(r.PlannedTotal)}** | **{Num(r.ActualTotal)}** | **{Num(r.ActualTotal - r.PlannedTotal)}** | **{Currencies.Format(r.Cost, r.Currency, 2)}** |");
        return sb.ToString();
    }

    public static string ToJson(TsReport r) => JsonSerializer.Serialize(new
    {
        project = r.ProjectName, year = r.Year, month = r.Month, currency = r.Currency,
        plannedHours = r.PlannedTotal, actualHours = r.ActualTotal, cost = r.Cost,
        lines = r.Lines.Select(l => new
        {
            person = l.Resource.Name, task = l.Task.Name, hourlyRate = l.Rate, plannedHours = l.PlannedTotal, actualHours = l.ActualTotal, cost = l.Cost,
            days = Enumerable.Range(0, r.Days).Where(i => l.Actual[i] > 0).Select(i => new { date = r.Day(i).ToString("yyyy-MM-dd"), hours = l.Actual[i] }),
        }),
    }, new JsonSerializerOptions { WriteIndented = true });

    /// <summary>A self-contained page that prints well (use "Save as PDF" from the print dialog).</summary>
    public static string ToHtml(TsReport r, ExcelExport.Translate t)
    {
        string E(string s) => WebUtility.HtmlEncode(s);
        var sb = new StringBuilder("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>" + E(t("x.timesheet")) + "</title><style>" +
            "body{font-family:Segoe UI,Arial,sans-serif;margin:28px;color:#1d2a1f}h1{font-size:22px;margin:0}p{color:#5a6a5c;margin:4px 0 18px}" +
            "table{border-collapse:collapse;font-size:11px;width:100%}th{background:#2F7D3E;color:#fff;padding:5px 4px;text-align:center}td{border-bottom:1px solid #e1e7e1;padding:4px;text-align:center}" +
            "td.l,th.l{text-align:left}td.n{text-align:right;font-variant-numeric:tabular-nums}tr.t td{font-weight:700;border-top:2px solid #2F7D3E}.off{background:#f3f5f3}@media print{body{margin:10mm}}" +
            "</style></head><body>");
        sb.Append("<h1>" + E(t("x.timesheet")) + " – " + E(Month(r)) + "</h1><p>" + E(r.ProjectName) + "</p><table><tr><th class=\"l\">" + E(t("x.person")) + "</th><th class=\"l\">" + E(t("x.task")) + "</th>");
        for (var i = 0; i < r.Days; i++) sb.Append("<th>" + (i + 1) + "</th>");
        sb.Append($"<th>{E(t("x.plannedHours"))}</th><th>{E(t("x.actualHours"))}</th><th>{E(t("x.variance"))}</th><th>{E(t("x.cost"))}</th></tr>");
        foreach (var l in r.Lines)
        {
            sb.Append($"<tr><td class=\"l\">{E(l.Resource.Name)}</td><td class=\"l\">{E(l.Task.Name)}</td>");
            for (var i = 0; i < r.Days; i++) sb.Append("<td" + (r.Day(i).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? " class=\"off\"" : "") + ">" + (l.Actual[i] > 0 ? Num(l.Actual[i]) : "") + "</td>");
            sb.Append($"<td class=\"n\">{Num(l.PlannedTotal)}</td><td class=\"n\">{Num(l.ActualTotal)}</td><td class=\"n\">{Num(l.Variance)}</td><td class=\"n\">{E(Currencies.Format(l.Cost, r.Currency, 2))}</td></tr>");
        }
        sb.Append($"<tr class=\"t\"><td class=\"l\">{E(t("x.total"))}</td><td></td>");
        foreach (var h in r.DayTotals()) sb.Append("<td>" + (h > 0 ? Num(h) : "") + "</td>");
        sb.Append($"<td class=\"n\">{Num(r.PlannedTotal)}</td><td class=\"n\">{Num(r.ActualTotal)}</td><td class=\"n\">{Num(r.ActualTotal - r.PlannedTotal)}</td><td class=\"n\">{E(Currencies.Format(r.Cost, r.Currency, 2))}</td></tr></table></body></html>");
        return sb.ToString();
    }

    public static byte[] Export(TsReport r, string format, ExcelExport.Translate t) => format switch
    {
        "xlsx" => ToXlsx(r, t),
        "csv" => new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(ToCsv(r, t))).ToArray(),
        "html" => Encoding.UTF8.GetBytes(ToHtml(r, t)),
        "md" => Encoding.UTF8.GetBytes(ToMarkdown(r, t)),
        _ => Encoding.UTF8.GetBytes(ToJson(r)),
    };
}
