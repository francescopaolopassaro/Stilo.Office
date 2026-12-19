using System.Diagnostics;
using System.Text;

namespace Stilo.Office.Core.Ai;

/// <summary>Un provider configurato in KodinnCli (<c>provider list</c>).</summary>
public sealed record ProviderInfo(string Name, string Kind, string Model, string? BaseUrl, bool IsDefault)
{
    /// <summary>Locale = gira su questo computer, senza chiave e senza rete: DesireeIA (motore integrato) e Ollama.</summary>
    public bool IsLocal => Kind is "desireeia" or "ollama";

    /// <summary>Il Free Router: i livelli gratuiti di molti provider come uno solo.</summary>
    public bool IsFreeRouter => Kind == "free-router";
}

/// <summary>Un modello di provider tra quelli che KodinnCli conosce (<c>provider kinds</c>): nome predefinito, tipo, descrizione, indirizzo.</summary>
public sealed record ProviderPreset(string Name, string Kind, string Description, string? BaseUrl)
{
    public bool NeedsApiKey => Kind is "anthropic" or "openai-compatible";
    public bool IsLocal => Kind is "desireeia" or "ollama";
    public bool IsFreeRouter => Kind == "free-router";
}

/// <summary>
/// Legge e cambia i provider di KodinnCli SENZA toccare il suo file cifrato: usa solo i suoi comandi
/// (<c>provider list|kinds|add|default|remove</c>). I testi analizzati sono quelli stampati da KodinnCli 0.9.10.
/// </summary>
public static class KodinnCliProviders
{
    /// <summary>Le righe di <c>provider list</c>: <c>* nome  tipo  modello  [indirizzo]</c>, l'asterisco marca il predefinito.</summary>
    public static IReadOnlyList<ProviderInfo> ParseList(string output)
    {
        var result = new List<ProviderInfo>();
        foreach (var raw in output.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.Length < 3) continue;
            var isDefault = line[0] == '*';
            var parts = line[1..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) continue;
            var last = parts[^1];
            var hasUrl = parts.Length >= 4 && last.StartsWith("http", StringComparison.OrdinalIgnoreCase);
            result.Add(new ProviderInfo(parts[0], parts[1], parts[2], hasUrl ? last : null, isDefault));
        }
        return result;
    }

    /// <summary>Le righe di <c>provider kinds</c>: <c>nome  kind=TIPO  descrizione  [indirizzo]</c>.</summary>
    public static IReadOnlyList<ProviderPreset> ParseKinds(string output)
    {
        var result = new List<ProviderPreset>();
        foreach (var raw in output.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var k = line.IndexOf("kind=", StringComparison.Ordinal);
            if (k < 0) continue;
            var name = line[..k].Trim();
            var rest = line[(k + 5)..].TrimStart();
            var sp = rest.IndexOf(' ');
            if (name.Length == 0 || sp < 0) continue;
            var kind = rest[..sp];
            var tail = rest[sp..].Trim();
            string? url = null;
            var lastSpace = tail.LastIndexOf(' ');
            if (lastSpace > 0 && tail[(lastSpace + 1)..].StartsWith("http", StringComparison.OrdinalIgnoreCase))
            { url = tail[(lastSpace + 1)..]; tail = tail[..lastSpace].TrimEnd(); }
            result.Add(new ProviderPreset(name, kind, tail, url));
        }
        return result;
    }

    /// <summary>Gli argomenti di <c>provider add</c>. La chiave va SOLO qui, mai in un file di Stilo né in un log.</summary>
    public static IReadOnlyList<string> AddArguments(string name, string kind, string model, string? baseUrl, string? apiKey, bool makeDefault)
    {
        var a = new List<string> { "provider", "add", name, "--kind", kind, "--model", model };
        if (!string.IsNullOrWhiteSpace(baseUrl)) { a.Add("--base-url"); a.Add(baseUrl); }
        if (!string.IsNullOrWhiteSpace(apiKey)) { a.Add("--api-key"); a.Add(apiKey); }
        if (makeDefault) a.Add("--default");
        return a;
    }

    /// <summary>Un nome valido per KodinnCli: lettere, cifre, trattino e sottolineato (il resto diventa un trattino).</summary>
    public static string SafeName(string name)
    {
        var s = new string((name ?? "").Trim().Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '-').ToArray()).Trim('-');
        return s.Length == 0 ? "provider" : s;
    }

    public static Task<IReadOnlyList<ProviderInfo>> ListAsync(string exe, CancellationToken ct = default)
        => RunAsync(exe, ["provider", "list"], ct).ContinueWith(t => ParseList(t.Result.Output), ct, TaskContinuationOptions.None, TaskScheduler.Default);

    public static Task<IReadOnlyList<ProviderPreset>> KindsAsync(string exe, CancellationToken ct = default)
        => RunAsync(exe, ["provider", "kinds"], ct).ContinueWith(t => ParseKinds(t.Result.Output), ct, TaskContinuationOptions.None, TaskScheduler.Default);

    public static Task<(int ExitCode, string Output)> SetDefaultAsync(string exe, string name, CancellationToken ct = default)
        => RunAsync(exe, ["provider", "default", name], ct);

    public static Task<(int ExitCode, string Output)> RemoveAsync(string exe, string name, CancellationToken ct = default)
        => RunAsync(exe, ["provider", "remove", name], ct);

    public static Task<(int ExitCode, string Output)> AddAsync(string exe, string name, string kind, string model, string? baseUrl, string? apiKey, bool makeDefault, CancellationToken ct = default)
        => RunAsync(exe, AddArguments(SafeName(name), kind, model, baseUrl, apiKey, makeDefault), ct);

    /// <summary>Esegue KodinnCli con questi argomenti (mai tramite shell), con tempo massimo di 60 secondi, e ne restituisce l'uscita.</summary>
    public static async Task<(int ExitCode, string Output)> RunAsync(string exe, IEnumerable<string> args, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        psi.Environment["NO_COLOR"] = "1";
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("KodinnCli non si è avviato");
        p.StandardInput.Close();
        var stdout = p.StandardOutput.ReadToEndAsync(ct);
        var stderr = p.StandardError.ReadToEndAsync(ct);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(60));
        try { await p.WaitForExitAsync(limit.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) { try { if (!p.HasExited) p.Kill(true); } catch { } if (ct.IsCancellationRequested) throw; return (-1, "KodinnCli non ha risposto in 60 secondi."); }
        var text = (await stdout.ConfigureAwait(false)) + (await stderr.ConfigureAwait(false));
        return (p.ExitCode, text);
    }
}
