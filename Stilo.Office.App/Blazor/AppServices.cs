using Microsoft.Extensions.DependencyInjection;

namespace Stilo.Office.Blazor;

/// <summary>
/// Container DI condiviso: servizi Stilo (stesse registrazioni di Kodinn, vedi FASI-PROGETTO §3.2)
/// e infrastruttura Blazor WebView. Costruito una sola volta prima dell'avvio di Avalonia.
/// </summary>
public static class AppServices
{
    public static IServiceProvider Services { get; private set; } = default!;

    public static void Initialize()
    {
        if (Services is not null) return;

        var services = new ServiceCollection();
        services.AddBlazorWebView();
        services.AddLogging();
        services.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider>(new StderrLoggerProvider());

        // --- Stilo (pacchetti MIT di nostra proprietà) ---
        Stilo.Editor.ServiceRegistration.AddStiloEditor(services);
        // Dizionari del correttore: file statici del pacchetto serviti dal nostro host (Fasi 2/6).
        Stilo.Maestro.ServiceRegistration.AddStiloMaestro(services, o => o.DictionaryProvider = async (code, ct) =>
        {
            var stream = StaticContent.Open($"_content/Stilo.Maestro/dictionaries/{code}.dix");
            if (stream is null) return null;
            return stream;
        });
        Stilo.Calc.ServiceRegistration.AddStiloCalc(services);
        Stilo.Presentation.Ui.ServiceRegistration.AddStiloPresentation(services);
        Stilo.Pdf.ServiceRegistration.AddStiloPdf(services);
        Stilo.Diagrams.ServiceRegistration.AddStiloDiagrams(services);
        Stilo.Reports.ServiceRegistration.AddStiloReports(services);

        Services = services.BuildServiceProvider();
    }
}
