namespace Stilo.Office.Project;

public enum WorkMode { Office, Remote, Hybrid }
public enum CostCategory { Equipment, License, Office, Travel, Other, Cloud, Ai }
public enum AbsenceKind { Vacation, Leave, Sick, Other }
public enum MeetingPlace { Office, Remote, Online }
public enum RiskStatus { Open, Mitigated, Closed }

/// <summary>A one-off or monthly project cost that is not labour: equipment, licences, office rent, travel...</summary>
public sealed class CostItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public CostCategory Category { get; set; }
    /// <summary>Amount of one occurrence.</summary>
    public double Amount { get; set; }
    /// <summary>Date of the (first) occurrence.</summary>
    public DateTime Date { get; set; } = DateTime.Today;
    /// <summary>Repeats every month (licences, rent).</summary>
    public bool Monthly { get; set; }
    /// <summary>Number of monthly occurrences (ignored when not monthly).</summary>
    public int Months { get; set; } = 1;
    /// <summary>Person accountable for the cost (for AI: who answers for its use and spending).</summary>
    public int? OwnerId { get; set; }
    /// <summary>Supplier or service (cloud provider, AI vendor, licence vendor...).</summary>
    public string? Provider { get; set; }
    /// <summary>Amount really spent so far (from the invoices or the cloud / AI billing); null = as scheduled.</summary>
    public double? ActualToDate { get; set; }

    public int Occurrences => Monthly ? Math.Max(1, Months) : 1;
    public double Total => Amount * Occurrences;
    public IEnumerable<DateTime> Dates() { for (var i = 0; i < Occurrences; i++) yield return Date.Date.AddMonths(i); }
}

/// <summary>A period in which a person is not available.</summary>
public sealed class Absence
{
    public int Id { get; set; }
    public int ResourceId { get; set; }
    public AbsenceKind Kind { get; set; }
    public DateTime Start { get; set; } = DateTime.Today;
    public DateTime End { get; set; } = DateTime.Today;
    public string? Notes { get; set; }
    public bool Covers(DateTime d) => d.Date >= Start.Date && d.Date <= End.Date;
}

public sealed class ProjectOffice
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Address { get; set; }
}

public sealed class Meeting
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public DateTime Start { get; set; } = DateTime.Today.AddHours(10);
    public int Minutes { get; set; } = 60;
    public MeetingPlace Place { get; set; }
    /// <summary>Office where the meeting takes place (when the place is an office).</summary>
    public int? OfficeId { get; set; }
    public List<int> Attendees { get; set; } = new();
    public string? Notes { get; set; }
    public Guid? CalendarId { get; set; }
}

public sealed class ProjectRisk
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    /// <summary>1 (rare) to 5 (almost certain).</summary>
    public int Probability { get; set; } = 3;
    /// <summary>1 (negligible) to 5 (severe).</summary>
    public int Impact { get; set; } = 3;
    public int? OwnerId { get; set; }
    public string? Mitigation { get; set; }
    public RiskStatus Status { get; set; }
    public int Score => Probability * Impact;
}

public sealed record CurrencyInfo(string Code, string Symbol, string Name);

public static class Currencies
{
    public static readonly CurrencyInfo[] All =
    [
        new("EUR", "€", "Euro"), new("USD", "$", "US Dollar"), new("GBP", "£", "Pound Sterling"), new("CHF", "CHF", "Swiss Franc"),
        new("JPY", "¥", "Yen"), new("CNY", "CN¥", "Yuan"), new("CAD", "CA$", "Canadian Dollar"), new("AUD", "A$", "Australian Dollar"),
        new("BRL", "R$", "Real"), new("MXN", "MX$", "Mexican Peso"), new("INR", "₹", "Indian Rupee"), new("PLN", "zł", "Zloty"),
        new("SEK", "kr", "Swedish Krona"), new("NOK", "kr", "Norwegian Krone"), new("DKK", "kr", "Danish Krone"), new("CZK", "Kč", "Koruna"),
        new("TRY", "₺", "Turkish Lira"), new("RON", "lei", "Leu"),
    ];

    public static CurrencyInfo Find(string? code) => All.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase)) ?? All[0];

    /// <summary>"1.234 €"-style text with the symbol written out, so it does not depend on the culture or on a font glyph.</summary>
    public static string Format(double v, string? code, int decimals = 0)
    {
        var info = Find(code);
        var n = Math.Round(v, decimals).ToString("N" + decimals, System.Globalization.CultureInfo.CurrentCulture);
        return info.Code is "USD" or "GBP" or "CAD" or "AUD" or "BRL" or "MXN" or "CNY" or "INR" ? info.Symbol + n : n + " " + info.Symbol;
    }
}

/// <summary>Hours a person really worked on a task on a day.</summary>
public sealed class TimeEntry
{
    public int ResourceId { get; set; }
    public int TaskId { get; set; }
    public DateTime Date { get; set; }
    public double Hours { get; set; }
}

/// <summary>Well-known cloud and AI providers, offered as suggestions when a cost is entered (any other name can be typed).</summary>
public static class ProviderCatalog
{
    public static readonly string[] Cloud =
    [
        "Amazon Web Services", "Microsoft Azure", "Google Cloud", "Oracle Cloud", "IBM Cloud", "Alibaba Cloud", "Tencent Cloud",
        "DigitalOcean", "Hetzner", "OVHcloud", "Scaleway", "Aruba Cloud", "Akamai (Linode)", "Cloudflare", "Vercel", "Netlify",
    ];

    public static readonly string[] Ai =
    [
        "Anthropic", "OpenAI", "Google Gemini", "Microsoft Azure OpenAI", "Amazon Bedrock", "Mistral AI", "Cohere", "Meta Llama",
        "xAI", "DeepSeek", "Perplexity", "Hugging Face", "GitHub Copilot", "Self-hosted models",
    ];

    /// <summary>Suggestions for a cost category: the providers of the area, then the others.</summary>
    public static string[] For(CostCategory c) => c switch
    {
        CostCategory.Cloud => [.. Cloud, .. Ai],
        CostCategory.Ai => [.. Ai, .. Cloud],
        _ => [.. Cloud, .. Ai],
    };
}

/// <summary>Where the plan is linked in Azure DevOps. The personal access token is NOT here: it never goes into the shared file.</summary>
public sealed class DevOpsLink
{
    /// <summary>Which external project provider this plan is linked to (id in the provider registry).</summary>
    public string Provider { get; set; } = "azuredevops";
    /// <summary>Access token, encrypted (never plain text). Only the user that saved it can read it back.</summary>
    public string? ProtectedToken { get; set; }
    /// <summary>Organisation URL, e.g. https://dev.azure.com/contoso</summary>
    public string Organization { get; set; } = "";
    public string Project { get; set; } = "";
    public string? Team { get; set; }
    /// <summary>Work item type used for the tasks sent to DevOps.</summary>
    public string TaskType { get; set; } = "Task";
    /// <summary>Work item type used for summary tasks (phases) sent to DevOps.</summary>
    public string SummaryType { get; set; } = "Feature";
    /// <summary>Also exchange start and finish dates (the field must exist in the process of the project).</summary>
    public bool SyncDates { get; set; }
    /// <summary>Only work items under this area path are read (empty = the whole project).</summary>
    public string? AreaPath { get; set; }
    public DateTime? LastSync { get; set; }
}

/// <summary>The synchronised fields as they were the last time plan and DevOps agreed.</summary>
public sealed class DevOpsSnapshot
{
    public int Rev { get; set; }
    public string? Title { get; set; }
    /// <summary>proposed, inprogress or completed.</summary>
    public string? Category { get; set; }
    public double? EstimateHours { get; set; }
    public string? Assignee { get; set; }
    public DateTime? Start { get; set; }
    public DateTime? Finish { get; set; }
}
