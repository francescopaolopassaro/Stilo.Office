using System.Globalization;
using System.Text.RegularExpressions;

namespace Stilo.Office.Project;

/// <summary>Text form of predecessor links: "2", "3SS+2", "4FF-1d" separated by commas or semicolons.</summary>
public static class DependencyText
{
    private static readonly Regex Item = new(@"^\s*(\d+)\s*(FS|SS|FF|SF)?\s*(?:([+-])\s*(\d+(?:[.,]\d+)?)\s*d?)?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string Format(IEnumerable<Dependency> deps) => string.Join(", ", deps.Select(Format));

    public static string Format(Dependency d)
    {
        var type = d.Type switch { DependencyType.StartToStart => "SS", DependencyType.FinishToFinish => "FF", DependencyType.StartToFinish => "SF", _ => string.Empty };
        var lag = Math.Abs(d.LagDays) < 1e-9 ? string.Empty : (d.LagDays > 0 ? "+" : "-") + Math.Abs(d.LagDays).ToString("0.##", CultureInfo.InvariantCulture);
        if (type.Length == 0 && lag.Length > 0) type = "FS";
        return d.TaskId.ToString(CultureInfo.InvariantCulture) + type + lag;
    }

    /// <summary>Parses the text; returns false (and no links) when any item is malformed.</summary>
    public static bool TryParse(string? text, out List<Dependency> deps)
    {
        deps = new List<Dependency>();
        if (string.IsNullOrWhiteSpace(text)) return true;
        foreach (var part in text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var m = Item.Match(part);
            if (!m.Success) { deps.Clear(); return false; }
            var type = m.Groups[2].Value.ToUpperInvariant() switch { "SS" => DependencyType.StartToStart, "FF" => DependencyType.FinishToFinish, "SF" => DependencyType.StartToFinish, _ => DependencyType.FinishToStart };
            var lag = m.Groups[4].Success ? double.Parse(m.Groups[4].Value.Replace(',', '.'), CultureInfo.InvariantCulture) * (m.Groups[3].Value == "-" ? -1 : 1) : 0;
            deps.Add(new Dependency(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), type, lag));
        }
        return true;
    }
}
