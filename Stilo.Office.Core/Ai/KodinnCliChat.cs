using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Stilo.Office.Core.Ai;

public enum ChatEventKind { Started, Text, Thinking, ToolUse, ToolResult, Finished }

/// <summary>Una riga di <c>--output-format stream-json</c> letta in un evento che la chat sa mostrare.</summary>
public sealed record ChatEvent(ChatEventKind Kind, string Text = "", string? SessionId = null, string? Model = null, string? Tool = null,
    bool IsError = false, long InputTokens = 0, long OutputTokens = 0, string? ToolId = null);

/// <summary>Come KodinnCli può comportarsi con le azioni che chiederebbero conferma: in questo uso non c'è nessuno a rispondere.</summary>
public enum AiPermission
{
    /// <summary>Rifiuta ciò che chiederebbe (default di KodinnCli senza terminale). Gli strumenti di Stilo hanno i PROPRI permessi.</summary>
    Ask,
    /// <summary>Modifica i file della cartella senza chiedere (<c>acceptEdits</c>).</summary>
    Edits,
    /// <summary>Approva tutto (<c>bypassPermissions</c>): solo se l'utente lo sceglie, e con la cartella di lavoro indicata.</summary>
    Full,
}

public static class StreamJson
{
    /// <summary>Un evento per riga; le righe che non servono alla chat (o non sono JSON) restano fuori.</summary>
    public static IEnumerable<ChatEvent> Parse(string line)
    {
        line = line.Trim();
        if (line.Length == 0 || line[0] != '{') yield break;
        JsonDocument doc;
        try { doc = JsonDocument.Parse(line); } catch (JsonException) { yield break; }
        using (doc)
        {
            var root = doc.RootElement;
            var type = Str(root, "type");
            switch (type)
            {
                case "system" when Str(root, "subtype") == "init":
                    yield return new ChatEvent(ChatEventKind.Started, SessionId: Str(root, "session_id"), Model: Str(root, "model"));
                    break;
                case "stream_event":
                    if (root.TryGetProperty("event", out var ev) && ev.TryGetProperty("delta", out var d))
                    {
                        var dt = Str(d, "type");
                        if (dt == "text_delta") yield return new ChatEvent(ChatEventKind.Text, Str(d, "text") ?? "");
                        else if (dt == "thinking_delta") yield return new ChatEvent(ChatEventKind.Thinking, Str(d, "thinking") ?? "");
                    }
                    break;
                case "assistant":
                    foreach (var block in Content(root))
                        if (Str(block, "type") == "tool_use")
                            yield return new ChatEvent(ChatEventKind.ToolUse, Summarise(block), Tool: Str(block, "name"), ToolId: Str(block, "id"));
                    break;
                case "user":
                    foreach (var block in Content(root))
                        if (Str(block, "type") == "tool_result")
                            yield return new ChatEvent(ChatEventKind.ToolResult, IsError: block.TryGetProperty("is_error", out var e) && e.ValueKind == JsonValueKind.True, ToolId: Str(block, "tool_use_id"));
                    break;
                case "result":
                    long inT = 0, outT = 0;
                    if (root.TryGetProperty("usage", out var u))
                    { inT = Long(u, "input_tokens"); outT = Long(u, "output_tokens"); }
                    yield return new ChatEvent(ChatEventKind.Finished, Str(root, "result") ?? "", SessionId: Str(root, "session_id"),
                        IsError: root.TryGetProperty("is_error", out var ie) && ie.ValueKind == JsonValueKind.True, InputTokens: inT, OutputTokens: outT);
                    break;
            }
        }
    }

    private static IEnumerable<JsonElement> Content(JsonElement root)
    {
        if (root.TryGetProperty("message", out var m) && m.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.Array)
            foreach (var b in c.EnumerateArray()) yield return b.Clone();
    }

    /// <summary>Una riga breve su cosa fa lo strumento: il nome del file o il comando, mai il contenuto intero.</summary>
    internal static string Summarise(JsonElement toolUse)
    {
        if (!toolUse.TryGetProperty("input", out var input) || input.ValueKind != JsonValueKind.Object) return "";
        foreach (var key in new[] { "path", "file_path", "command", "url", "query", "pattern", "id" })
            if (input.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String)
            {
                var s = v.GetString() ?? "";
                return s.Length > 120 ? s[..120] + "…" : s;
            }
        return "";
    }

    private static string? Str(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static long Long(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.TryGetInt64(out var n) ? n : 0;
}

/// <summary>
/// Una conversazione con KodinnCli. Ogni messaggio avvia <c>KodinnCli -p … --output-format stream-json</c> (un processo, mai tramite shell)
/// e la conversazione continua con <c>--resume ID</c>: KodinnCli tiene la cronologia, Stilo ricorda solo l'id.
/// </summary>
public sealed class KodinnCliChat(string executable, string workingFolder)
{
    public string? SessionId { get; private set; }
    public string? Provider { get; set; }
    public AiPermission Permission { get; set; } = AiPermission.Ask;

    /// <summary>Il server MCP di Stilo (indirizzo e token), se attivo: KodinnCli lo usa per leggere e cambiare i documenti aperti.</summary>
    public (string Url, string Token)? StiloMcp { get; set; }

    /// <summary>Gli argomenti di una richiesta. Pura, per provarla senza processo.</summary>
    internal IReadOnlyList<string> BuildArguments(string prompt, string? mcpConfigFile)
    {
        var a = new List<string> { "-p", prompt, "--output-format", "stream-json", "--include-partial-messages", "--verbose", "--trust" };
        if (SessionId is not null) { a.Add("--resume"); a.Add(SessionId); }
        if (!string.IsNullOrWhiteSpace(Provider)) { a.Add("--model"); a.Add(Provider); }
        switch (Permission)
        {
            case AiPermission.Edits: a.Add("--permission-mode"); a.Add("acceptEdits"); break;
            case AiPermission.Full: a.Add("--permission-mode"); a.Add("bypassPermissions"); break;
        }
        // Senza terminale nessuno può approvare gli strumenti MCP: si autorizzano QUELLI di Stilo (provato: altrimenti KodinnCli li rifiuta).
        // I permessi veri li decide Stilo, che chiede conferma per scritture e cancellazioni (Impostazioni > Server MCP).
        // Anche la LETTURA di file (allegati, documenti) va autorizzata: senza terminale la richiesta resterebbe senza risposta e KodinnCli rifiuterebbe.
        // Sono solo strumenti di lettura; scrivere e modificare restano governati dal permesso scelto qui sopra.
        a.Add("--allowed-tools"); a.Add(ReadOnlyTools + (mcpConfigFile is not null ? "," + StiloToolPrefix : ""));
        if (mcpConfigFile is not null) { a.Add("--mcp-config"); a.Add(mcpConfigFile); }
        // KodinnCli ha accesso a TUTTI i suoi strumenti (shell, file, web, skill…) e ai permessi totali; per i documenti Office la preferenza per gli strumenti di Stilo la dà l'istruzione di sistema.
        // NB: «--tools» non va usato: nasconderebbe gli strumenti MCP di Stilo.
        a.Add("--disallowed-tools"); a.Add(Disallowed);
        if (!string.IsNullOrWhiteSpace(SystemPrompt)) { a.Add("--append-system-prompt"); a.Add(SystemPrompt); }   // la domanda interna di KodinnCli non ha nessuno che risponda in modalità -p: le domande passano dai blocchi ask della dock
        return a;
    }

    /// <summary>Il nome con cui KodinnCli vede gli strumenti del server «stilo-office» (<c>mcp__SERVER__STRUMENTO</c>).</summary>
    /// <summary>Gli strumenti di sola lettura di KodinnCli: leggere un file, cercare per nome, cercare nel testo.</summary>
    /// <summary>Istruzione aggiunta al prompt di sistema (come usare Stilo): la imposta chi usa la chat, già nella lingua dell'utente.</summary>
    public string? SystemPrompt { get; set; }

    /// <summary>Unico strumento non offerto: «ask» (una domanda a terminale, in -p nessuno può rispondere: le domande passano dalle schede della dock). Tutto il resto resta a disposizione.</summary>
    public const string Disallowed = "ask";

    public const string ReadOnlyTools = "Read,Glob,Grep";

    public const string StiloToolPrefix = "mcp__stilo-office";

    /// <summary>La configurazione MCP per KodinnCli, nel formato <c>{"mcpServers":…}</c> di Claude.</summary>
    internal static string McpConfigJson(string url, string token) => JsonSerializer.Serialize(new
    {
        mcpServers = new Dictionary<string, object>
        {
            ["stilo-office"] = new { type = "http", url, headers = new Dictionary<string, string> { ["Authorization"] = "Bearer " + token } },
        },
    });

    /// <summary>Invia un messaggio e restituisce gli eventi man mano che arrivano. Annullare ferma e chiude il processo con tutto il suo albero.</summary>
    public async IAsyncEnumerable<ChatEvent> SendAsync(string prompt, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        string? configFile = null;
        try
        {
            if (StiloMcp is { } mcp)
            {
                // Il token sta in un file dell'utente, non nella riga di comando (che altri programmi possono leggere).
                var dir = Path.Combine(AppData.Dir, "ai"); Directory.CreateDirectory(dir);
                configFile = Path.Combine(dir, $"mcp-{Guid.NewGuid():N}.json");
                await File.WriteAllTextAsync(configFile, McpConfigJson(mcp.Url, mcp.Token), ct).ConfigureAwait(false);
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(configFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            var psi = new ProcessStartInfo(executable)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
                WorkingDirectory = Directory.Exists(workingFolder) ? workingFolder : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            };
            psi.Environment["NO_COLOR"] = "1";
            foreach (var a in BuildArguments(prompt, configFile)) psi.ArgumentList.Add(a);

            using var process = Process.Start(psi) ?? throw new InvalidOperationException("KodinnCli non si è avviato");
            process.StandardInput.Close();
            var stderr = process.StandardError.ReadToEndAsync(CancellationToken.None);
            using var reg = ct.Register(() => { try { if (!process.HasExited) process.Kill(true); } catch { } });

            var finished = false;
            string? line;
            while ((line = await process.StandardOutput.ReadLineAsync(CancellationToken.None).ConfigureAwait(false)) is not null)
            {
                foreach (var ev in StreamJson.Parse(line))
                {
                    if (ev.SessionId is not null) SessionId = ev.SessionId;
                    if (ev.Kind == ChatEventKind.Finished) finished = true;
                    yield return ev;
                }
            }
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (!finished)
            {
                var err = (await stderr.ConfigureAwait(false)).Trim();
                yield return new ChatEvent(ChatEventKind.Finished, err.Length > 0 ? err : $"KodinnCli si è fermato (codice {process.ExitCode}).", IsError: true);
            }
        }
        finally { if (configFile is not null) { try { File.Delete(configFile); } catch { } } }
    }

    /// <summary>Riparte da una conversazione nuova.</summary>
    public void Reset() => SessionId = null;
}
