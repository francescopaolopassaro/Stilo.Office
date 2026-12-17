using System.Text;
using Stilo.Office.Core;

namespace Stilo.Office.App.Systems;

/// <summary>
/// The application is a Windows (no console) program, so everything written with Console.WriteLine / Console.Error
/// (the Blazor logs, the local HTTP server, errors) goes to a file in the data folder: <c>logs\stilo-office.log</c>.
/// When it passes 2 MB it is renamed to <c>stilo-office.old.log</c> (one old file is kept). In a debug run the text
/// also still goes to the console.
/// </summary>
internal static class AppLog
{
    private const long MaxBytes = 2 * 1024 * 1024;
    public static string Path { get; private set; } = "";

    public static void Start()
    {
        try
        {
            var dir = System.IO.Path.Combine(AppData.Dir, "logs");
            Directory.CreateDirectory(dir);
            Path = System.IO.Path.Combine(dir, "stilo-office.log");
            try
            {
                if (File.Exists(Path) && new FileInfo(Path).Length > MaxBytes)
                {
                    var old = System.IO.Path.Combine(dir, "stilo-office.old.log");
                    File.Move(Path, old, overwrite: true);
                }
            }
            catch { /* another instance has it open: keep appending */ }

            var stream = new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            var file = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
            var outW = new Tee(file, Console.Out, "");
            var errW = new Tee(file, Console.Error, "[ERR] ");
            Console.SetOut(outW); Console.SetError(errW);
            Console.WriteLine($"==== Stilo Office {typeof(AppLog).Assembly.GetName().Version} started {DateTime.Now:yyyy-MM-dd HH:mm:ss} (pid {Environment.ProcessId}) ====");

            AppDomain.CurrentDomain.UnhandledException += (_, e) => Console.Error.WriteLine("Unhandled exception: " + e.ExceptionObject);
            TaskScheduler.UnobservedTaskException += (_, e) => { Console.Error.WriteLine("Unobserved task exception: " + e.Exception); e.SetObserved(); };
        }
        catch { /* logging must never stop the application */ }
    }

    /// <summary>Writes each line to the file with a time stamp (and to the original writer).</summary>
    private sealed class Tee(TextWriter file, TextWriter? console, string tag) : TextWriter
    {
        private readonly object _lock = new();
        private bool _lineStart = true;
        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value) => Emit(value.ToString());
        public override void Write(string? value) { if (value != null) Emit(value); }
        public override void Write(char[] buffer, int index, int count) => Emit(new string(buffer, index, count));
        public override void WriteLine(string? value) => Emit((value ?? "") + Environment.NewLine);
        public override void WriteLine() => Emit(Environment.NewLine);

        private void Emit(string text)
        {
            lock (_lock)
            {
                try
                {
                    var sb = new StringBuilder();
                    foreach (var ch in text)
                    {
                        if (_lineStart && ch != '\r' && ch != '\n') { sb.Append(DateTime.Now.ToString("HH:mm:ss.fff ")).Append(tag); _lineStart = false; }
                        sb.Append(ch);
                        if (ch == '\n') _lineStart = true;
                    }
                    file.Write(sb.ToString());
                    console?.Write(text);
                }
                catch { }
            }
        }
    }
}
