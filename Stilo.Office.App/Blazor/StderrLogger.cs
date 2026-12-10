using Microsoft.Extensions.Logging;

namespace Stilo.Office.Blazor;

/// <summary>Logger minimale su stderr (warning+): rende visibili le eccezioni dei componenti Blazor nella WebView.</summary>
internal sealed class StderrLoggerProvider : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new L(categoryName);
    public void Dispose() { }

    private sealed class L(string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => level >= LogLevel.Warning;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> fmt)
        {
            if (!IsEnabled(level)) return;
            Console.Error.WriteLine($"[Blazor {level}] {category}: {fmt(state, ex)}");
            if (ex is not null) Console.Error.WriteLine(ex.ToString());
        }
    }
}
