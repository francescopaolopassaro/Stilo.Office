using System.Net;
using System.Text;

namespace Stilo.Office.Project;

public enum ReportKind { Overview, LateTasks, Milestones, Overallocated, CashFlow, Workload }

/// <summary>Built-in reports as one printable HTML page (print to PDF from the browser). Texts come through the translator ("prj." keys without the prefix).</summary>
public static class Reports
{
    public static string Html(ProjectPlan p, ReportKind kind, Func<string, string> t)
    {
        p.Schedule();
        string E(string s) => WebUtility.HtmlEncode(s);
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html><head><meta charset='utf-8'><title>").Append(E(p.Name)).Append("</title><style>body{font-family:Segoe UI,Arial,sans-serif;margin:32px;color:#1f2937}h1{margin:0 0 4px}h2{margin-top:28px}table{border-collapse:collapse;width:100%;margin-top:8px}th,td{border-bottom:1px solid #e5e7eb;padding:6px 10px;text-align:left;font-size:13px}th{background:#f3f6f3;font-size:12px;color:#64748b}.r{text-align:right}.bad{color:#c0392b}.muted{color:#64748b}.bar{background:#e5eae5;height:8px;border-radius:4px;width:120px}.bar i{display:block;height:8px;border-radius:4px;background:#2f7d3e}@media print{body{margin:12px}}</style></head><body>");
        sb.Append("<h1>").Append(E(p.Name)).Append("</h1><div class='muted'>").Append(E(t("rep." + kind.ToString().ToLowerInvariant()))).Append(" · ").Append(DateTime.Now.ToString("d")).Append("</div>");
        void Table(string[] head, IEnumerable<string[]> rows, int numericFrom = int.MaxValue)
        {
            sb.Append("<table><tr>"); foreach (var h in head) sb.Append("<th>").Append(E(h)).Append("</th>"); sb.Append("</tr>");
            foreach (var r in rows) { sb.Append("<tr>"); for (var i = 0; i < r.Length; i++) sb.Append(i >= numericFrom ? "<td class='r'>" : "<td>").Append(r[i].StartsWith("<") ? r[i] : E(r[i])).Append("</td>"); sb.Append("</tr>"); }
            sb.Append("</table>");
        }
        var leaves = p.Tasks.Where(x => !x.IsSummary).ToList();
        string Who(ProjectTask x) => string.Join(", ", x.Assignments.Select(a => p.Resources.FirstOrDefault(r => r.Id == a.ResourceId)?.Name).Where(n => n != null));
        switch (kind)
        {
            case ReportKind.Overview:
            {
                var evm = Economics.Compute(p);
                Table([t("rep.indicator"), t("rep.value")],
                [
                    [t("rep.period"), p.Tasks.Count > 0 ? p.Tasks.Min(x => x.Start).ToString("d") + " – " + p.Tasks.Max(x => x.Finish).ToString("d") : "–"],
                    [t("rep.progress"), Math.Round(p.Progress) + " %"],
                    [t("rep.tasks"), $"{leaves.Count(x => x.IsComplete)} / {leaves.Count}"],
                    [t("rep.budget"), p.Money(p.Budget, 0)], [t("rep.forecast"), p.Money(evm.Eac, 0)], [t("rep.spent"), p.Money(evm.Ac, 0)],
                    ["CPI / SPI", evm.Cpi.ToString("0.00") + " / " + evm.Spi.ToString("0.00")],
                ]);
                var alerts = Health.Analyze(p);
                if (alerts.Count > 0) { sb.Append("<h2>").Append(E(t("rep.alerts"))).Append("</h2>"); Table([t("rep.level"), t("rep.alert")], alerts.Select(a => new[] { a.Level.ToString(), t("alert." + a.Code) + " " + string.Join(" · ", a.Args) })); }
                break;
            }
            case ReportKind.LateTasks:
                Table([t("rep.task"), t("rep.owner"), t("rep.finish"), t("rep.late"), t("rep.percent")],
                    leaves.Where(x => x.Finish.Date < p.Today && !x.IsComplete).OrderBy(x => x.Finish).Select(x => new[] { x.Wbs + " " + x.Name, Who(x), x.Finish.ToString("d"), "<span class='bad'>" + (p.Today - x.Finish.Date).Days + " " + E(t("rep.days")) + "</span>", Math.Round(x.PercentComplete) + " %" }));
                break;
            case ReportKind.Milestones:
                Table([t("rep.milestone"), t("rep.date"), t("rep.status")],
                    p.Tasks.Where(x => x.IsMilestone).OrderBy(x => x.Start).Select(x => new[] { x.Name, x.Start.ToString("d"), x.IsComplete ? t("rep.done") : x.Start.Date < p.Today ? t("rep.overdue") : t("rep.upcoming") }));
                break;
            case ReportKind.Overallocated:
            {
                var over = Health.Overloads(p);
                Table([t("rep.person"), t("rep.days"), t("rep.peak")], over.Select(kv => new[] { p.Resources.First(r => r.Id == kv.Key).Name, kv.Value.Days.ToString(), kv.Value.Peak.ToString("0.#") }), 1);
                if (over.Count == 0) sb.Append("<p class='muted'>").Append(E(t("rep.noneOver"))).Append("</p>");
                break;
            }
            case ReportKind.CashFlow:
            {
                var run = 0.0;
                Table([t("rep.month"), t("rep.cost"), t("rep.cumulative")], Economics.ByMonth(p).Select(m => { run += m.Value; return new[] { m.Month.ToString("MMMM yyyy"), p.Money(m.Value, 0), p.Money(run, 0) }; }), 1);
                break;
            }
            case ReportKind.Workload:
                Table([t("rep.person"), t("rep.tasks"), t("rep.hours"), t("rep.cost")],
                    p.TotalsByResource().Select(kv => new[] { p.Resources.First(r => r.Id == kv.Key).Name, leaves.Count(x => x.Assignments.Any(a => a.ResourceId == kv.Key)).ToString(), kv.Value.Hours.ToString("0"), p.Money(kv.Value.Cost, 0) }), 1);
                break;
        }
        sb.Append("</body></html>");
        return sb.ToString();
    }
}
