using System.Text;
using Stilo.Calc.Components;
using Stilo.Calc.Engine;
using Stilo.Calc.Models;
using Stilo.Calc.Xlsx;
using Stilo.Documents.Converters;
using Stilo.Documents.Presentation;
using Stilo.Office.Core;

namespace Stilo.Office.Blazor.Documents;

/// <summary>
/// Lettura e scrittura dei file di Stilo Office (porting della logica di Kodinn:
/// CoWorkDocumentService / CoWorkOfficeService): qualsiasi formato → ciò che il modulo mostra.
/// </summary>
public static class DocumentIO
{
    // ── Writer: qualsiasi formato → HTML ──────────────────────────────────────────────────

    public static string ReadAsHtml(string path)
    {
        var ext = FileFormats.ExtensionOf(path);
        switch (ext)
        {
            case ".docx" or ".dotx":
                using (var s = File.OpenRead(path))
                    return new DocxToHtmlConverter().ConvertAsync(s).GetAwaiter().GetResult();
            case ".pdf":
                using (var s = File.OpenRead(path))
                    return new PdfToHtmlConverter().ConvertAsync(s).GetAwaiter().GetResult();
            case ".html" or ".htm":
                return PrepareHtmlForEditor(File.ReadAllText(path), Path.GetDirectoryName(path));
            case ".md" or ".markdown":
                return MarkdownConverter.MarkdownToHtml(File.ReadAllText(path));
            default:
                // .txt (e ogni altro testo): testo semplice in paragrafi.
                return "<p>" + System.Net.WebUtility.HtmlEncode(File.ReadAllText(path))
                    .Replace("\r\n", "\n").Replace("\n\n", "</p><p>").Replace("\n", "<br>") + "</p>";
        }
    }

    /// <summary>
    /// Da una pagina HTML intera al CONTENUTO modificabile nell'editor: si tiene il corpo, si
    /// tolgono script/stili/link, gli attributi on… e javascript:, e le immagini locali vengono
    /// incorporate come data URI (da sole non si risolverebbero dentro la WebView).
    /// </summary>
    public static string PrepareHtmlForEditor(string html, string? baseDir)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        var doc = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(html);
        var body = doc.Body;
        if (body is null) return "";

        foreach (var el in body.QuerySelectorAll("script,style,link,base,meta,iframe,frame,object,embed,noscript,video,audio,source,track,template").ToList())
            el.Remove();

        foreach (var el in body.QuerySelectorAll("*").ToList())
        {
            foreach (var a in el.Attributes.ToList())
            {
                string n = a.Name;
                bool script = n.StartsWith("on", StringComparison.OrdinalIgnoreCase)
                              || ((n is "href" or "src" or "action" or "formaction" or "xlink:href")
                                  && a.Value.TrimStart().StartsWith("javascript:", StringComparison.OrdinalIgnoreCase));
                if (script || n.Equals("srcset", StringComparison.OrdinalIgnoreCase)) el.RemoveAttribute(n);
            }
        }

        foreach (var img in body.QuerySelectorAll("img").ToList())
        {
            string src = (img.GetAttribute("src") ?? "").Trim();
            if (src.Length == 0 || src.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                || src.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                || src.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) continue;

            string? data = TryInlineLocalImage(src, baseDir);
            if (data is not null) img.SetAttribute("src", data);
            else
            {
                string alt = img.GetAttribute("alt") ?? "";
                if (alt.Length > 0) img.Replace(doc.CreateTextNode(alt)); else img.Remove();
            }
        }

        return body.InnerHtml;
    }

    private static string? TryInlineLocalImage(string src, string? baseDir)
    {
        try
        {
            if (string.IsNullOrEmpty(baseDir)) return null;
            string rel = Uri.UnescapeDataString(src.Split('#', '?')[0]).Replace('/', Path.DirectorySeparatorChar);
            string full = Path.GetFullPath(Path.Combine(baseDir, rel));
            // Solo dentro la cartella del documento: un "../../" non deve poter portare ad altri file.
            string root = Path.GetFullPath(baseDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;
            var fi = new FileInfo(full);
            if (!fi.Exists || fi.Length > 3 * 1024 * 1024) return null;
            string? mime = fi.Extension.ToLowerInvariant() switch
            {
                ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".gif" => "image/gif",
                ".webp" => "image/webp", ".bmp" => "image/bmp", ".ico" => "image/x-icon", ".svg" => "image/svg+xml",
                _ => null,
            };
            return mime is null ? null : "data:" + mime + ";base64," + Convert.ToBase64String(File.ReadAllBytes(full));
        }
        catch { return null; }
    }

    // ── Writer: HTML → formato del file ───────────────────────────────────────────────────

    /// <summary>Salva l'html nel formato deciso dall'estensione del file (docx/html/md/txt).</summary>
    public static void SaveWriter(string html, string path)
    {
        var ext = FileFormats.ExtensionOf(path);
        byte[] bytes = ext switch
        {
            ".docx" or ".dotx" => ToBytes(new HtmlToDocxConverter().ConvertAsync(html).GetAwaiter().GetResult()),
            ".pdf" => ToBytes(new HtmlToPdfConverter().ConvertAsync(html).GetAwaiter().GetResult()),
            ".html" or ".htm" => Encoding.UTF8.GetBytes(WrapHtml(html)),
            _ => Encoding.UTF8.GetBytes(MarkdownConverter.HtmlToMarkdown(html)),
        };
        WriteAtomic(path, bytes);
    }

    private static string WrapHtml(string body) =>
        "<!doctype html>\n<html><head><meta charset=\"utf-8\"></head><body>\n" + body + "\n</body></html>\n";

    private static byte[] ToBytes(Stream s)
    {
        if (s.CanSeek) s.Position = 0;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        s.Dispose();
        return ms.ToArray();
    }

    // ── Calc: file → foglio ───────────────────────────────────────────────────────────────

    public static CalcEngine LoadCalc(string path)
    {
        var ext = FileFormats.ExtensionOf(path);
        var data = File.ReadAllBytes(path);
        if (ext is ".csv" or ".tsv") return EngineFromCsv(data, ext);
        return XlsxWorkbook.Import(data);
    }

    private static CalcEngine EngineFromCsv(byte[] data, string ext)
    {
        var engine = CalcEngine.CreateWithDefaultFunctions();
        engine.GetOrCreateSheet("Sheet1");
        string text = CsvImport.Decode(data, "utf-8");
        var options = CsvImport.Detect(text);
        if (ext == ".tsv") { options.Tab = true; options.Comma = false; options.Semicolon = false; }
        CsvImport.Import(engine, "Sheet1", text, new CellAddress(0, 0), options);
        engine.Recalculate();
        return engine;
    }

    // ── Presentazioni: file → deck ────────────────────────────────────────────────────────

    public static Stilo.Presentation.Models.Presentation LoadDeck(string path) =>
        PptxImport.Read(File.ReadAllBytes(path)).Presentation;

    // ── Scrittura atomica ─────────────────────────────────────────────────────────────────

    /// <summary>Scrittura di byte già pronti (xlsx, pptx, pdf) con sostituzione atomica.</summary>
    public static void WriteFile(string path, byte[] bytes) => WriteAtomic(path, bytes);

    private static void WriteAtomic(string path, byte[] bytes)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string tmp = path + ".stilo-tmp";
        File.WriteAllBytes(tmp, bytes);
        File.Move(tmp, path, overwrite: true);
    }
}
