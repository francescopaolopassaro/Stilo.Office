using System.Text;

namespace Stilo.Office.Project;

/// <summary>A file attached to a decision, runbook or specification: a document, a spreadsheet, a diagram, a presentation…</summary>
public sealed class Attachment
{
    public string Name { get; set; } = "";
    /// <summary>Full path of the file on disk.</summary>
    public string Path { get; set; } = "";
    public string? Note { get; set; }
    public DateTime Added { get; set; } = DateTime.Now;
}

public enum AdrStatus { Proposed, Accepted, Rejected, Deprecated, Superseded }
public enum RunbookSeverity { Low, Medium, High, Critical }
public enum SpecStatus { Draft, InReview, Approved, Implemented, Obsolete }
public enum Priority { Must, Should, Could, Wont }

/// <summary>Architecture Decision Record (MADR style): one decision, why it was taken and what follows from it.</summary>
public sealed class Adr
{
    public int Id { get; set; }
    /// <summary>Files attached to this document (Office documents open in their Stilo module).</summary>
    public List<Attachment> Attachments { get; set; } = new();
    public string Title { get; set; } = "";
    public AdrStatus Status { get; set; } = AdrStatus.Proposed;
    public DateTime Date { get; set; } = DateTime.Today;
    /// <summary>Who decides or answers for the decision.</summary>
    public int? OwnerId { get; set; }
    public string? Context { get; set; }
    public string? Decision { get; set; }
    public string? Consequences { get; set; }
    public string? Alternatives { get; set; }
    /// <summary>The ADR that replaced this one.</summary>
    public int? SupersededBy { get; set; }
    public string Code => "ADR-" + Id.ToString("000");
}

/// <summary>Operational procedure for an incident or a routine job.</summary>
public sealed class Runbook
{
    public int Id { get; set; }
    /// <summary>Files attached to this document (Office documents open in their Stilo module).</summary>
    public List<Attachment> Attachments { get; set; } = new();
    public string Title { get; set; } = "";
    /// <summary>System or service the procedure is about.</summary>
    public string? Service { get; set; }
    public int? OwnerId { get; set; }
    public RunbookSeverity Severity { get; set; } = RunbookSeverity.Medium;
    /// <summary>When to use it: the symptom or alert.</summary>
    public string? Trigger { get; set; }
    public List<string> Steps { get; set; } = new();
    public string? Rollback { get; set; }
    public string? Contacts { get; set; }
    public DateTime? LastReviewed { get; set; }
    /// <summary>Days after which the runbook must be reviewed again.</summary>
    public int ReviewEveryDays { get; set; } = 90;
    public string Code => "RB-" + Id.ToString("000");
    public DateTime? NextReview => LastReviewed?.AddDays(ReviewEveryDays);
}

public sealed class SpecRequirement
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
    public Priority Priority { get; set; } = Priority.Must;
    public string? Acceptance { get; set; }
    /// <summary>Task that implements it (traceability).</summary>
    public int? TaskId { get; set; }
    public bool Done { get; set; }
}

public sealed class Specification
{
    public int Id { get; set; }
    /// <summary>Files attached to this document (Office documents open in their Stilo module).</summary>
    public List<Attachment> Attachments { get; set; } = new();
    public string Title { get; set; } = "";
    public string Version { get; set; } = "1.0";
    public SpecStatus Status { get; set; } = SpecStatus.Draft;
    public int? OwnerId { get; set; }
    public string? Goal { get; set; }
    public string? Scope { get; set; }
    public List<SpecRequirement> Requirements { get; set; } = new();
    public string? Notes { get; set; }
    public string Code => "SPEC-" + Id.ToString("000");
    public int DoneCount => Requirements.Count(r => r.Done);
    public int NextRequirementId() => Requirements.Count == 0 ? 1 : Requirements.Max(r => r.Id) + 1;
}

/// <summary>Markdown for the documentation (ADR in MADR layout). The translator receives keys such as "md.context".</summary>
public static class DocsExport
{
    private static string Who(ProjectPlan p, int? id) => p.Resources.FirstOrDefault(r => r.Id == id)?.Name ?? "";
    private static void Section(StringBuilder sb, string head, string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return;
        sb.AppendLine("## " + head).AppendLine().AppendLine(body.Trim()).AppendLine();
    }

    public static string AdrMarkdown(ProjectPlan p, Adr a, Func<string, string> t)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {a.Code}: {a.Title}").AppendLine();
        sb.AppendLine($"* {t("md.status")}: {t("adr." + a.Status.ToString().ToLowerInvariant())}");
        sb.AppendLine($"* {t("md.date")}: {a.Date:yyyy-MM-dd}");
        if (Who(p, a.OwnerId) is { Length: > 0 } w) sb.AppendLine($"* {t("md.deciders")}: {w}");
        if (a.SupersededBy is { } s && p.Adrs.FirstOrDefault(x => x.Id == s) is { } n) sb.AppendLine($"* {t("md.supersededBy")}: {n.Code} – {n.Title}");
        sb.AppendLine();
        Section(sb, t("md.context"), a.Context);
        Section(sb, t("md.decision"), a.Decision);
        Section(sb, t("md.consequences"), a.Consequences);
        Section(sb, t("md.alternatives"), a.Alternatives);
        return sb.ToString();
    }

    public static string RunbookMarkdown(ProjectPlan p, Runbook r, Func<string, string> t)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {r.Code}: {r.Title}").AppendLine();
        if (!string.IsNullOrWhiteSpace(r.Service)) sb.AppendLine($"* {t("md.service")}: {r.Service}");
        sb.AppendLine($"* {t("md.severity")}: {t("rb." + r.Severity.ToString().ToLowerInvariant())}");
        if (Who(p, r.OwnerId) is { Length: > 0 } w) sb.AppendLine($"* {t("md.owner")}: {w}");
        if (r.LastReviewed is { } d) sb.AppendLine($"* {t("md.lastReviewed")}: {d:yyyy-MM-dd} ({t("md.every")} {r.ReviewEveryDays} {t("md.days")})");
        sb.AppendLine();
        Section(sb, t("md.trigger"), r.Trigger);
        if (r.Steps.Count > 0)
        {
            sb.AppendLine("## " + t("md.steps")).AppendLine();
            for (var i = 0; i < r.Steps.Count; i++) sb.AppendLine($"{i + 1}. {r.Steps[i]}");
            sb.AppendLine();
        }
        Section(sb, t("md.rollback"), r.Rollback);
        Section(sb, t("md.contacts"), r.Contacts);
        return sb.ToString();
    }

    public static string SpecMarkdown(ProjectPlan p, Specification s, Func<string, string> t)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {s.Code}: {s.Title}").AppendLine();
        sb.AppendLine($"* {t("md.version")}: {s.Version}");
        sb.AppendLine($"* {t("md.status")}: {t("spec." + s.Status.ToString().ToLowerInvariant())}");
        if (Who(p, s.OwnerId) is { Length: > 0 } w) sb.AppendLine($"* {t("md.owner")}: {w}");
        sb.AppendLine();
        Section(sb, t("md.goal"), s.Goal);
        Section(sb, t("md.scope"), s.Scope);
        if (s.Requirements.Count > 0)
        {
            sb.AppendLine("## " + t("md.requirements")).AppendLine();
            sb.AppendLine($"| ID | {t("md.priority")} | {t("md.requirement")} | {t("md.acceptance")} | {t("md.task")} | {t("md.done")} |").AppendLine("| --- | --- | --- | --- | --- | --- |");
            foreach (var r in s.Requirements)
                sb.AppendLine($"| R{r.Id} | {t("prio." + r.Priority.ToString().ToLowerInvariant())} | {r.Text.Replace("|", "/")} | {(r.Acceptance ?? "").Replace("|", "/")} | {p.Tasks.FirstOrDefault(x => x.Id == r.TaskId)?.Name ?? ""} | {(r.Done ? "✔" : "")} |");
            sb.AppendLine();
        }
        Section(sb, t("md.notes"), s.Notes);
        return sb.ToString();
    }

    /// <summary>Everything in one Markdown document: ADRs, runbooks and specifications.</summary>
    public static string AllMarkdown(ProjectPlan p, Func<string, string> t)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# " + p.Name).AppendLine();
        if (p.Adrs.Count > 0) { sb.AppendLine("# " + t("md.adrs")).AppendLine(); foreach (var a in p.Adrs.OrderBy(a => a.Id)) sb.AppendLine(AdrMarkdown(p, a, t)); }
        if (p.Specs.Count > 0) { sb.AppendLine("# " + t("md.specs")).AppendLine(); foreach (var s in p.Specs.OrderBy(s => s.Id)) sb.AppendLine(SpecMarkdown(p, s, t)); }
        if (p.Runbooks.Count > 0) { sb.AppendLine("# " + t("md.runbooks")).AppendLine(); foreach (var r in p.Runbooks.OrderBy(r => r.Id)) sb.AppendLine(RunbookMarkdown(p, r, t)); }
        return sb.ToString();
    }
}
