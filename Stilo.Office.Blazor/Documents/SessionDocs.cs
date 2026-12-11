using Stilo.Calc.Components;
using Stilo.Calc.Engine;
using Stilo.Calc.Models;
using Stilo.Calc.Xlsx;
using Stilo.Documents.Presentation;
using Stilo.Presentation.Models;

namespace Stilo.Office.Blazor.Documents;

/// <summary>Stato vivo di un documento Writer (html dell'editor), conservato nella sessione.</summary>
public sealed class WriterDoc
{
    public string Html { get; set; } = "<p></p>";
    public bool Loaded { get; set; }
}

/// <summary>Stato vivo di un documento Calc (il foglio è l'oggetto condiviso con StiloCalc).</summary>
public sealed class CalcDoc
{
    public CalcEngine? Engine { get; set; }
    public bool Loaded { get; set; }
}

/// <summary>Stato vivo di una presentazione.</summary>
public sealed class DeckDoc
{
    public Stilo.Presentation.Models.Presentation? Deck { get; set; }
    public bool Loaded { get; set; }
}

/// <summary>Stato vivo di un diagramma (i byte del file + nome mostrato).</summary>
public sealed class DiagramDoc
{
    public Func<string, byte[]>? Snapshot { get; set; }
    public byte[]? Bytes { get; set; }
    public string? FileName { get; set; }
    public bool Loaded { get; set; }
}

/// <summary>Stato vivo di un PDF (i byte del file + nome mostrato).</summary>
public sealed class PdfDoc
{
    public byte[]? Bytes { get; set; }
    public string? FileName { get; set; }
    public bool Loaded { get; set; }
}
