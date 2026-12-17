using System.Globalization;
using System.Xml.Linq;

namespace Stilo.Office.Project;

/// <summary>Import and export of Microsoft Project XML (MSPDI), the exchange format that Microsoft Project, Project Online, Project for the web exports, GanttProject, ProjectLibre and others read and write.</summary>
public static class MsProjectXml
{
    private static readonly XNamespace N = "http://schemas.microsoft.com/project";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ── export ──

    public static string Export(ProjectPlan p)
    {
        p.Schedule();
        var hpd = p.Calendar.HoursPerDay;
        string Dur(double days) { var min = (int)Math.Round(days * hpd * 60); return $"PT{min / 60}H{min % 60}M0S"; }
        string Dt(DateTime d, bool end) => d.Date.AddHours(end ? 17 : 8).ToString("s", Inv);

        var tasks = new XElement(N + "Tasks");
        tasks.Add(new XElement(N + "Task", new XElement(N + "UID", 0), new XElement(N + "ID", 0), new XElement(N + "Name", p.Name), new XElement(N + "OutlineLevel", 0), new XElement(N + "Summary", 1)));
        var n = 0;
        foreach (var t in p.Tasks)
        {
            n++;
            var x = new XElement(N + "Task",
                new XElement(N + "UID", t.Id), new XElement(N + "ID", n), new XElement(N + "Name", t.Name),
                new XElement(N + "OutlineLevel", t.OutlineLevel), new XElement(N + "OutlineNumber", t.Wbs),
                new XElement(N + "Start", Dt(t.Start, false)), new XElement(N + "Finish", Dt(t.Finish, true)),
                new XElement(N + "Duration", Dur(t.IsSummary ? t.SpanDays : t.DurationDays)), new XElement(N + "DurationFormat", 7),
                new XElement(N + "PercentComplete", (int)Math.Round(t.PercentComplete)),
                new XElement(N + "Summary", t.IsSummary ? 1 : 0), new XElement(N + "Milestone", t.IsMilestone ? 1 : 0), new XElement(N + "Critical", t.IsCritical ? 1 : 0));
            if (!string.IsNullOrWhiteSpace(t.Notes)) x.Add(new XElement(N + "Notes", t.Notes));
            if (t.Constraint != ConstraintType.Asap && t.ConstraintDate is { } cd)
            {
                var code = t.Constraint switch { ConstraintType.MustStartOn => 2, ConstraintType.MustFinishOn => 3, ConstraintType.StartNoEarlierThan => 4, ConstraintType.StartNoLaterThan => 5, ConstraintType.FinishNoEarlierThan => 6, _ => 7 };
                var finish = t.Constraint is ConstraintType.MustFinishOn or ConstraintType.FinishNoEarlierThan or ConstraintType.FinishNoLaterThan;
                x.Add(new XElement(N + "ConstraintType", code), new XElement(N + "ConstraintDate", Dt(cd, finish)));
            }
            if (t.Deadline is { } dl) x.Add(new XElement(N + "Deadline", Dt(dl, true)));
            foreach (var d in t.Predecessors)
                x.Add(new XElement(N + "PredecessorLink", new XElement(N + "PredecessorUID", d.TaskId),
                    new XElement(N + "Type", d.Type switch { DependencyType.FinishToFinish => 0, DependencyType.FinishToStart => 1, DependencyType.StartToFinish => 2, _ => 3 }),
                    new XElement(N + "LinkLag", (int)Math.Round(d.LagDays * hpd * 600)), new XElement(N + "LagFormat", 7)));
            tasks.Add(x);
        }

        var resources = new XElement(N + "Resources", new XElement(N + "Resource", new XElement(N + "UID", 0), new XElement(N + "ID", 0), new XElement(N + "Type", 1)));
        var k = 0;
        foreach (var r in p.Resources)
        {
            k++;
            var x = new XElement(N + "Resource", new XElement(N + "UID", r.Id), new XElement(N + "ID", k), new XElement(N + "Name", r.Name), new XElement(N + "Type", 1),
                new XElement(N + "MaxUnits", r.MaxUnits.ToString("0.##", Inv)), new XElement(N + "StandardRate", p.RateOf(r).ToString("0.####", Inv)), new XElement(N + "StandardRateFormat", 2));
            if (!string.IsNullOrWhiteSpace(r.Email)) x.Add(new XElement(N + "EmailAddress", r.Email));
            resources.Add(x);
        }

        var assigns = new XElement(N + "Assignments");
        var a = 0;
        foreach (var t in p.Tasks)
            foreach (var asg in t.Assignments)
                assigns.Add(new XElement(N + "Assignment", new XElement(N + "UID", ++a), new XElement(N + "TaskUID", t.Id), new XElement(N + "ResourceUID", asg.ResourceId), new XElement(N + "Units", asg.Units.ToString("0.##", Inv))));

        var doc = new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(N + "Project",
                new XElement(N + "SaveVersion", 14), new XElement(N + "Name", p.Name), new XElement(N + "Title", p.Name),
                new XElement(N + "StartDate", Dt(p.Start, false)), new XElement(N + "FinishDate", Dt(p.Tasks.Count > 0 ? p.Tasks.Max(t => t.Finish) : p.Start, true)),
                new XElement(N + "MinutesPerDay", (int)(hpd * 60)), new XElement(N + "MinutesPerWeek", (int)(hpd * 60 * 5)), new XElement(N + "DaysPerMonth", 20),
                new XElement(N + "CurrencySymbol", Currencies.Find(p.Currency).Symbol), new XElement(N + "CurrencyCode", p.Currency),
                tasks, resources, assigns));
        return doc.Declaration + Environment.NewLine + doc.Root;
    }

    // ── import ──

    /// <summary>Reads an MSPDI document into a new plan. Unknown content is ignored; dates come from the schedule, so only start, durations, links and constraints are taken.</summary>
    public static ProjectPlan Import(string xml)
    {
        var root = XDocument.Parse(xml).Root ?? throw new FormatException("Not a Microsoft Project XML file.");
        if (root.Name.LocalName != "Project") throw new FormatException("Not a Microsoft Project XML file.");
        XElement? E(XElement e, string n) => e.Elements().FirstOrDefault(c => c.Name.LocalName == n);
        string? S(XElement e, string n) => E(e, n)?.Value;
        double D(string? v) => double.TryParse(v, NumberStyles.Float, Inv, out var d) ? d : 0;
        DateTime? Dt(string? v) => DateTime.TryParse(v, Inv, DateTimeStyles.None, out var d) ? d : null;

        var p = new ProjectPlan { Name = S(root, "Title") ?? S(root, "Name") ?? "Project" };
        if (Dt(S(root, "StartDate")) is { } sd) p.Start = sd.Date;
        var mpd = D(S(root, "MinutesPerDay")); if (mpd >= 60) p.Calendar.HoursPerDay = mpd / 60;
        var hpd = p.Calendar.HoursPerDay;
        var cur = S(root, "CurrencyCode"); if (!string.IsNullOrWhiteSpace(cur) && Currencies.All.Any(c => c.Code == cur)) p.Currency = cur!;

        double Days(string? iso)
        {
            if (string.IsNullOrWhiteSpace(iso)) return 0;
            var m = System.Text.RegularExpressions.Regex.Match(iso, @"^P(?:(\d+)D)?T?(?:(\d+(?:\.\d+)?)H)?(?:(\d+(?:\.\d+)?)M)?(?:(\d+(?:\.\d+)?)S)?$");
            if (!m.Success) return 0;
            double g(int i) => m.Groups[i].Success ? double.Parse(m.Groups[i].Value, Inv) : 0;
            return Math.Round((g(1) * hpd + g(2) + g(3) / 60 + g(4) / 3600) / hpd, 2);
        }

        var resMap = new Dictionary<string, int>();
        foreach (var r in root.Descendants().Where(e => e.Name.LocalName == "Resource" && e.Parent?.Name.LocalName == "Resources"))
        {
            var uid = S(r, "UID"); var name = S(r, "Name");
            if (uid == null || uid == "0" && string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(name)) continue;
            var person = p.AddResource(name!);
            person.Email = S(r, "EmailAddress");
            var rate = D(S(r, "StandardRate")); if (rate > 0) person.Rate = rate;
            var mu = D(S(r, "MaxUnits")); if (mu > 0) person.MaxUnits = mu;
            resMap[uid] = person.Id;
        }

        var map = new Dictionary<string, ProjectTask>();
        var links = new List<(ProjectTask T, string Pred, DependencyType Type, double Lag)>();
        foreach (var t in root.Descendants().Where(e => e.Name.LocalName == "Task" && e.Parent?.Name.LocalName == "Tasks"))
        {
            var uid = S(t, "UID"); var level = (int)D(S(t, "OutlineLevel"));
            if (uid == null || level == 0 && S(t, "Summary") == "1" && map.Count == 0) continue;   // the project summary row
            var task = p.AddTask(S(t, "Name") ?? "", Days(S(t, "Duration")), Math.Max(1, level));
            task.PercentComplete = D(S(t, "PercentComplete"));
            task.Notes = S(t, "Notes");
            if (S(t, "Milestone") == "1") task.DurationDays = 0;
            if (Dt(S(t, "Deadline")) is { } dl) task.Deadline = dl.Date;
            var ct = (int)D(S(t, "ConstraintType"));
            if (Dt(S(t, "ConstraintDate")) is { } cd && ct is >= 2 and <= 7)
            {
                task.Constraint = ct switch { 2 => ConstraintType.MustStartOn, 3 => ConstraintType.MustFinishOn, 4 => ConstraintType.StartNoEarlierThan, 5 => ConstraintType.StartNoLaterThan, 6 => ConstraintType.FinishNoEarlierThan, _ => ConstraintType.FinishNoLaterThan };
                task.ConstraintDate = cd.Date;
            }
            map[uid] = task;
            foreach (var l in t.Elements().Where(e => e.Name.LocalName == "PredecessorLink"))
            {
                var type = (int)D(S(l, "Type")) switch { 0 => DependencyType.FinishToFinish, 2 => DependencyType.StartToFinish, 3 => DependencyType.StartToStart, _ => DependencyType.FinishToStart };
                var fmt = (int)D(S(l, "LagFormat")); var lag = D(S(l, "LinkLag"));
                var lagDays = fmt is 3 or 4 or 5 or 6 ? lag / 600 / hpd : fmt is 7 or 8 or 20 or 21 ? lag / 4800 : lag / 600 / hpd;   // tenths of a minute → days
                if (S(l, "PredecessorUID") is { } pu) links.Add((task, pu, type, Math.Round(lagDays, 2)));
            }
        }
        foreach (var (t, pred, type, lag) in links)
            if (map.TryGetValue(pred, out var pt) && pt != t) t.Predecessors.Add(new Dependency(pt.Id, type, lag));

        foreach (var a in root.Descendants().Where(e => e.Name.LocalName == "Assignment" && e.Parent?.Name.LocalName == "Assignments"))
            if (S(a, "TaskUID") is { } tu && S(a, "ResourceUID") is { } ru && map.TryGetValue(tu, out var task) && resMap.TryGetValue(ru, out var rid) && task.Assignments.All(x => x.ResourceId != rid))
                task.Assignments.Add(new Assignment(rid, D(S(a, "Units")) is var u and > 0 ? u : 1));

        p.Renumber();
        p.Schedule();
        return p;
    }
}
