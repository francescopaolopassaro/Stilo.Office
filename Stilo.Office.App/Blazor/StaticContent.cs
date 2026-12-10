namespace Stilo.Office.Blazor;

/// <summary>
/// Accesso ai contenuti statici (wwwroot + _content dei pacchetti) anche al di fuori del
/// server HTTP: serve per i dizionari Maestro, che vengono letti prima/nella richiesta Blazor.
/// </summary>
public static class StaticContent
{
    /// <summary>Impostato dall'<see cref="BlazorHost"/> all'avvio.</summary>
    public static Func<string, Stream?>? Resolver { get; set; }

    public static Stream? Open(string relativePath)
    {
        try
        {
            return Resolver?.Invoke(relativePath);
        }
        catch
        {
            return null;
        }
    }
}
