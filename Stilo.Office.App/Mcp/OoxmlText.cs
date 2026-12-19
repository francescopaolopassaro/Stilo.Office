using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Stilo.Office.App.Mcp;

/// <summary>Testo di un .xlsx o di un .pptx letto direttamente dal pacchetto OOXML (uno zip di XML), senza aprire il documento nell'app.</summary>
internal static class OoxmlText
{
    private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";

    private static int Number(string name) => int.TryParse(Regex.Match(name, @"(\d+)\.xml$").Groups[1].Value, out var n) ? n : 0;

    private static XDocument Load(ZipArchiveEntry e) { using var s = e.Open(); return XDocument.Load(s); }

    public static string Workbook(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var shared = new List<string>();
        if (zip.GetEntry("xl/sharedStrings.xml") is { } ss)
            foreach (var si in Load(ss).Descendants(S + "si")) shared.Add(string.Concat(si.Descendants(S + "t").Select(t => t.Value)));

        var names = new List<string>();
        if (zip.GetEntry("xl/workbook.xml") is { } wb) names = Load(wb).Descendants(S + "sheet").Select(x => (string?)x.Attribute("name") ?? "").ToList();

        var sb = new StringBuilder();
        var sheets = zip.Entries.Where(e => Regex.IsMatch(e.FullName, @"^xl/worksheets/sheet\d+\.xml$")).OrderBy(e => Number(e.FullName)).ToList();
        for (var i = 0; i < sheets.Count; i++)
        {
            sb.AppendLine("## " + (i < names.Count ? names[i] : "Sheet" + (i + 1)));
            foreach (var row in Load(sheets[i]).Descendants(S + "row"))
            {
                var cells = new List<string>();
                foreach (var c in row.Elements(S + "c"))
                {
                    var type = (string?)c.Attribute("t");
                    var v = c.Element(S + "v")?.Value ?? "";
                    var f = c.Element(S + "f")?.Value;
                    var value = type switch
                    {
                        "s" when int.TryParse(v, out var idx) && idx >= 0 && idx < shared.Count => shared[idx],
                        "inlineStr" => string.Concat(c.Descendants(S + "t").Select(t => t.Value)),
                        _ => v,
                    };
                    if (value.Length == 0 && f is null) continue;
                    cells.Add(((string?)c.Attribute("r") ?? "?") + "=" + value + (f is null ? "" : "  [=" + f + "]"));
                }
                if (cells.Count > 0) sb.AppendLine(string.Join("\t", cells));
            }
            if (sb.Length > 70000) break;
        }
        return sb.ToString();
    }

    public static string Slides(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var sb = new StringBuilder();
        var slides = zip.Entries.Where(e => Regex.IsMatch(e.FullName, @"^ppt/slides/slide\d+\.xml$")).OrderBy(e => Number(e.FullName)).ToList();
        for (var i = 0; i < slides.Count; i++)
        {
            sb.AppendLine($"## Slide {i + 1}");
            foreach (var p in Load(slides[i]).Descendants(A + "p"))
            {
                var line = string.Concat(p.Descendants(A + "t").Select(t => t.Value));
                if (line.Length > 0) sb.AppendLine(line);
            }
            var notes = zip.GetEntry($"ppt/notesSlides/notesSlide{Number(slides[i].FullName)}.xml");
            if (notes is not null)
            {
                var n = string.Join(" ", Load(notes).Descendants(A + "t").Select(t => t.Value)).Trim();
                if (n.Length > 0) sb.AppendLine("(note) " + n);
            }
        }
        return sb.ToString();
    }
}
