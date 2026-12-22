using System.IO.Pipes;
using System.Text;

namespace Stilo.Office.App.Systems;

/// <summary>
/// Singola istanza (Fase 6): un mutex dice se Stilo Office è già in esecuzione; in tal caso il
/// nuovo processo inoltra i propri argomenti (i file da aprire) all'istanza già attiva tramite
/// una named pipe e termina. Così un doppio clic su un file .docx apre una tab nella finestra
/// già aperta invece di una seconda istanza.
/// </summary>
public static class SingleInstance
{
    private const string MutexName = "Stilo.Office.SingleInstance";
    private const string PipeName = "Stilo.Office.Open";

    private static Mutex? _mutex;

    /// <summary>
    /// Chiamato dal processo primario quando un'istanza secondaria invia i propri file:
    /// argomenti vuoti = l'utente ha solo riavviato l'app (va portata in primo piano).
    /// </summary>
    public static event Action<string[]>? LaunchReceived;

    /// <summary>True se questa è l'unica istanza (e il server delle pipe è avviato).</summary>
    public static bool TryBecomePrimary()
    {
        try
        {
            _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
            if (!createdNew)
            {
                _mutex.Dispose();
                _mutex = null;
                return false;
            }
        }
        catch (Exception ex)
        {
            // Problemi col mutex (permessi): meglio una doppia istanza che non avviarsi.
            Console.Error.WriteLine("[Stilo.Office] Mutex singola istanza non disponibile: " + ex.Message);
        }

        _ = Task.Run(ServerLoopAsync);
        return true;
    }

    /// <summary>Inoltra gli argomenti all'istanza già attiva. False se non è raggiungibile.</summary>
    public static bool ForwardToPrimary(string[] args)
    {
        try
        {
            using var client = new NamedPipeClientStream(
                ".", PipeName, PipeDirection.Out, PipeOptions.Asynchronous);
            client.Connect(3000);

            using var writer = new StreamWriter(client, new UTF8Encoding(false))
            {
                AutoFlush = true,
                NewLine = "\n",
            };
            foreach (var arg in args) writer.WriteLine(arg);
            writer.WriteLine(string.Empty);   // fine argomenti
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[Stilo.Office] Inoltro all'istanza attiva fallito: " + ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Attende fino a 20 s che un'altra istanza mostri una finestra. Se non succede, la termina
    /// e restituisce true (si può diventare primari); false se l'istanza è sana.
    /// </summary>
    public static bool ReplaceStalePrimary()
    {
        try
        {
            using var self = System.Diagnostics.Process.GetCurrentProcess();
            for (var i = 0; i < 40; i++)
            {
                var others = System.Diagnostics.Process.GetProcessesByName(self.ProcessName)
                    .Where(p => p.Id != self.Id).ToList();
                try
                {
                    if (others.Count == 0) return true;
                    if (others.Any(p => { p.Refresh(); return p.MainWindowHandle != IntPtr.Zero; })) return false;
                }
                finally { foreach (var p in others) p.Dispose(); }
                Thread.Sleep(500);
            }

            foreach (var p in System.Diagnostics.Process.GetProcessesByName(self.ProcessName).Where(p => p.Id != self.Id))
            {
                try { p.Kill(true); p.WaitForExit(3000); } catch { }
                p.Dispose();
            }
            Thread.Sleep(300);
            return true;
        }
        catch { return false; }
    }

    private static async Task ServerLoopAsync()
    {
        while (true)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await server.WaitForConnectionAsync();

                var args = new List<string>();
                using (var reader = new StreamReader(server, Encoding.UTF8))
                {
                    string? line;
                    while ((line = await reader.ReadLineAsync()) is not null)
                    {
                        if (line.Length == 0) break;   // fine argomenti
                        args.Add(line);
                    }
                }

                LaunchReceived?.Invoke(args.ToArray());
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[Stilo.Office] Server singola istanza: " + ex.Message);
                try { await Task.Delay(500); } catch { /* riprova */ }
            }
        }
    }
}
