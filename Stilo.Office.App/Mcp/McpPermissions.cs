using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Stilo.Office.Core;

namespace Stilo.Office.App.Mcp;

/// <summary>Autorizzazione delle chiamate: strumenti disattivati, politica per categoria, cartelle consentite e conferma dell'utente.</summary>
internal static class McpPermissions
{
    private static readonly Lazy<Dictionary<string, (McpCategory cat, bool path, string title)>> Map = new(() =>
    {
        var d = new Dictionary<string, (McpCategory, bool, string)>();
        foreach (var t in new[] { typeof(AppTools), typeof(ImageTools), typeof(WriterTools) })
            foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.Static))
                if (m.GetCustomAttribute<McpServerToolAttribute>() is { } a && m.GetCustomAttribute<McpPermAttribute>() is { } p)
                    d[a.Name ?? m.Name] = (p.Category, p.UsesPath, a.Title ?? a.Name ?? m.Name);
        return d;
    });

    public static IReadOnlyDictionary<string, (McpCategory cat, bool path, string title)> Tools => Map.Value;

    public static bool IsVisible(string tool)
    {
        var s = McpSettings.Instance;
        return Map.Value.TryGetValue(tool, out var i) && !s.DisabledTools.Contains(tool) && s.PolicyOf(i.cat) != McpPolicy.Off;
    }

    public static async ValueTask<CallToolResult> Authorize(RequestContext<CallToolRequestParams> ctx, McpRequestHandler<CallToolRequestParams, CallToolResult> next, CancellationToken ct)
    {
        var s = McpSettings.Instance; var name = ctx.Params!.Name;
        string summary = Summarize(ctx.Params.Arguments);
        void Log(string outcome, McpCategory c) => s.Log(new McpAuditEntry(DateTime.Now, name, c, summary, outcome));
        if (!Map.Value.TryGetValue(name, out var info)) throw new McpException("Strumento sconosciuto: " + name);
        if (s.DisabledTools.Contains(name)) { Log("disattivato", info.cat); throw new McpException($"Lo strumento '{name}' è disattivato nelle impostazioni di Stilo Office."); }
        var dock = ctx.Services?.GetService(typeof(Microsoft.AspNetCore.Http.IHttpContextAccessor)) is Microsoft.AspNetCore.Http.IHttpContextAccessor acc && acc.HttpContext?.Items.ContainsKey("stilo.dock") == true;   // dock Kodinn di Stilo: permessi totali di lettura, scrittura ed esecuzione
        if (dock)
        {
            try { var rd = await next(ctx, ct); Log("ok (dock)", info.cat); return rd; }
            catch (Exception ex) { Log("errore (dock): " + ex.Message, info.cat); throw; }
        }
        var policy = s.PolicyOf(info.cat);
        if (policy == McpPolicy.Off) { Log("categoria disattivata", info.cat); throw new McpException($"La categoria '{info.cat}' è disattivata nelle impostazioni di Stilo Office."); }
        if (info.path && ctx.Params.Arguments is { } args && args.TryGetValue("path", out var pv) && pv.ValueKind == JsonValueKind.String && pv.GetString() is { Length: > 0 } path && !s.IsPathAllowed(path, info.cat == McpCategory.Read))
        { Log("cartella non consentita", info.cat); throw new McpException("Percorso fuori dalle cartelle consentite nelle impostazioni di Stilo Office: " + path); }
        if (policy == McpPolicy.Ask && !s.SessionAllowed.Contains(name))
        {
            var answer = await Dispatcher.UIThread.InvokeAsync(() => AskAsync(name, info.title, info.cat, summary));
            if (answer == 0) { Log("negato", info.cat); throw new McpException("L'utente ha negato l'operazione."); }
            if (answer == 2) s.SessionAllowed.Add(name);
        }
        try { var r = await next(ctx, ct); Log("ok", info.cat); return r; }
        catch (Exception ex) { Log("errore: " + ex.Message, info.cat); throw; }
    }

    private static string Summarize(IDictionary<string, JsonElement>? a) =>
        a is null ? "" : string.Join(", ", a.Select(kv => kv.Key + "=" + (kv.Value.ToString() is { Length: > 60 } v ? v[..60] + "…" : kv.Value.ToString())));

    /// <summary>0 = nega, 1 = consenti una volta, 2 = consenti per questa sessione.</summary>
    private static async Task<int> AskAsync(string tool, string title, McpCategory cat, string summary)
    {
        var owner = (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (owner is null) return 0;
        var w = new McpConfirmWindow(tool, title, cat, summary);
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        cts.Token.Register(() => Dispatcher.UIThread.Post(() => w.Close(0)));
        return await w.ShowDialog<int>(owner);
    }
}
