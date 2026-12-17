namespace Stilo.Office.Core;

/// <summary>Moduli di Stilo Office (un'unica app, un solo eseguibile).</summary>
public enum OfficeModule
{
    Home,
    Writer,
    Calc,
    Presentations,
    Pdf,
    Diagrams,
    Images,
    Calendar,
    Project,
}

/// <summary>
/// Estensioni di file gestite dai pacchetti Stilo e instradamento del modulo che le apre.
/// Fonte: Kodinn (CoWorkDocumentService / CoWorkOfficeService) — vedi FASI-PROGETTO.md §3.4.
/// </summary>
public static class FileFormats
{
    public static readonly string[] WriterExtensions = [".docx", ".dotx", ".html", ".htm", ".md", ".markdown", ".txt", ".pdf"];
    public static readonly string[] CalcExtensions = [".xlsx", ".xlsm", ".xltx", ".csv", ".tsv"];
    public static readonly string[] PresentationExtensions = [".pptx", ".potx"];
    public static readonly string[] PdfExtensions = [".pdf"];
    public static readonly string[] DiagramsExtensions = [".vsdx", ".vsd", ".vdx", ".vssx", ".vstx", ".mmd", ".mermaid", ".sdi"];
    public static readonly string[] ProjectExtensions = [".sprj"];
    public static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tga", ".ico", ".tif", ".tiff", ".psd", ".sip"];

    /// <summary>Tutte le estensioni da associare a Stilo Office su Windows / Linux / macOS.</summary>
    public static readonly string[] AllExtensions =
        WriterExtensions
            .Concat(CalcExtensions)
            .Concat(PresentationExtensions)
            .Concat(PdfExtensions)
            .Concat(DiagramsExtensions)
            .Concat(ProjectExtensions)
            .Concat(ImageExtensions)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(e => e, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public static string ExtensionOf(string path) =>
        Path.GetExtension(path ?? "").ToLowerInvariant();

    /// <summary>Modulo che deve aprire il file (`.pdf` va al visualizzatore Pdf).</summary>
    public static OfficeModule ModuleOf(string path) => ExtensionOf(path) switch
    {
        ".xlsx" or ".xlsm" or ".xltx" or ".csv" or ".tsv" => OfficeModule.Calc,
        ".pptx" or ".potx" => OfficeModule.Presentations,
        ".pdf" => OfficeModule.Pdf,
        ".vsdx" or ".vsd" or ".vdx" or ".vssx" or ".vstx" or ".mmd" or ".mermaid" or ".sdi" => OfficeModule.Diagrams,
        ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".tga" or ".ico" or ".tif" or ".tiff" or ".psd" or ".sip" => OfficeModule.Images,
        ".sprj" => OfficeModule.Project,
        "" => OfficeModule.Home,
        _ => OfficeModule.Writer,
    };

    public static bool IsSupported(string path) =>
        AllExtensions.Contains(ExtensionOf(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>Etichetta del modulo per l'UI.</summary>
    public static string LabelOf(OfficeModule module) => module switch
    {
        OfficeModule.Writer => "Writer",
        OfficeModule.Calc => "Calc",
        OfficeModule.Presentations => "Presentazioni",
        OfficeModule.Pdf => "Pdf",
        OfficeModule.Diagrams => "Diagrammi",
        OfficeModule.Images => "Immagini",
        OfficeModule.Calendar => "Calendario",
        OfficeModule.Project => "Project",
        _ => "Home",
    };
}
