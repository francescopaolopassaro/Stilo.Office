namespace Stilo.Office.Core;

/// <summary>
/// Dialoghi nativi di Avalonia esposti al lato Blazor: stanno nello stesso processo, quindi
/// basta una coppia di delegate impostate dall'app (MainWindow) per far aprire/salvare file
/// con i dialoghi di sistema dal contenuto della WebView.
/// </summary>
public static class NativeBridge
{
    /// <summary>Apre un file e ne restituisce il percorso locale (null = annullato).</summary>
    /// <param name="extensions">Estensioni accettate, con il punto iniziale (es. ".docx").</param>
    public static Func<string[], Task<string?>>? OpenFile { get; set; }

    /// <summary>Chiede dove salvare e restituisce il percorso locale (null = annullato).</summary>
    /// <param name="suggestedName">Nome file suggerito (con estensione).</param>
    /// <param name="extensions">Estensioni salvabili, con il punto iniziale.</param>
    public static Func<string, string[], Task<string?>>? SaveFile { get; set; }

    public static async Task<string?> OpenFileAsync(params string[] extensions) =>
        OpenFile is null ? null : await OpenFile(extensions);

    public static async Task<string?> SaveFileAsync(string suggestedName, params string[] extensions) =>
        SaveFile is null ? null : await SaveFile(suggestedName, extensions);
}
