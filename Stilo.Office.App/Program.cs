using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Stilo.Office.App.Systems;
using Stilo.Office.Core;

namespace Stilo.Office.App;

internal static class Program
{
    /// <summary>Argomenti di riga di comando: un file da aprire (associazioni / "StiloOffice.exe f.docx").</summary>
    public static string[] LaunchArguments { get; private set; } = [];

    /// <summary>
    /// File inviati da un'istanza secondaria mentre questa stava ancora creando la finestra:
    /// vengono consumati in <c>MainWindow.OnOpened</c>.
    /// </summary>
    public static List<string> PendingLaunches { get; } = [];

    [STAThread]
    public static void Main(string[] args)
    {
        // Velopack: gestisce gli hook di installazione/aggiornamento/disinstallazione e, in quel caso, esce subito.
        Velopack.VelopackApp.Build().Run();

        // Log su file (l'app Release non ha console): vedi AppLog.
        AppLog.Start();

        LaunchArguments = args;

        // Lingua (file Pkl): prima di qualunque UI, così shell, pagine Blazor e componenti partono già tradotti.
        Loc.Instance.Initialize();

        // Container DI (servizi Stilo + infrastruttura Blazor WebView) prima dell'avvio di Avalonia.
        Stilo.Office.Blazor.AppServices.Initialize();

        // Le notifiche di stato (Core) devono arrivare sul thread UI di Avalonia.
        UiThread.Marshaller = action => Avalonia.Threading.Dispatcher.UIThread.Post(action);

        // Singola istanza: se Stilo Office è già in esecuzione, i file (o il semplice avvio)
        // finiscono nella finestra già aperta e questo processo esce.
        if (!SingleInstance.TryBecomePrimary())
        {
            Console.WriteLine("[Stilo.Office] Istanza già attiva: inoltro i file e chiudo.");
            SingleInstance.ForwardToPrimary(args);

            // Se l'istanza primaria è rimasta viva senza finestra (zombie), la sostituiamo invece di non aprire nulla.
            if (!SingleInstance.ReplaceStalePrimary() || !SingleInstance.TryBecomePrimary())
                return;
            Console.WriteLine("[Stilo.Office] Istanza precedente senza finestra: sostituita.");
        }

        // Un'altra istanza (o un secondo avvio) ci invia i propri argomenti.
        SingleInstance.LaunchReceived += paths => UiThread.Post(() => ForwardToWindow(paths));

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    private static void ForwardToWindow(string[] paths)
    {
        // La finestra potrebbe non esistere ancora: in quel caso i file restano in coda.
        if (Avalonia.Application.Current?.ApplicationLifetime
                is IClassicDesktopStyleApplicationLifetime { MainWindow: Views.MainWindow window })
        {
            window.BringToFront(paths);
        }
        else
        {
            PendingLaunches.AddRange(paths);
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
