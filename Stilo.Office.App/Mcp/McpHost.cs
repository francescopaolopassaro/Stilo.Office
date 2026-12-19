using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using Stilo.Office.Core;

namespace Stilo.Office.App.Mcp;

/// <summary>Server MCP (Streamable HTTP, SDK ufficiale) in ascolto solo su 127.0.0.1, con token Bearer, controllo dell'Origin e permessi per strumento.</summary>
public sealed class McpHost
{
    public static McpHost Instance { get; } = new();

    /// <summary>Token della dock Kodinn: generato a ogni avvio, mai salvato su disco. Dà i permessi totali (nessun limite di cartelle, nessuna conferma).</summary>
    public static string DockToken { get; } = "so_dock_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();

    private WebApplication? _app;
    public bool IsRunning => _app is not null;
    public string? LastError { get; private set; }
    public event Action? StateChanged;

    public string Url => $"http://127.0.0.1:{McpSettings.Instance.Port}/mcp";

    public async Task StartAsync()
    {
        if (_app is not null) return;
        var s = McpSettings.Instance;
        try
        {
            var b = WebApplication.CreateSlimBuilder();
            b.Logging.ClearProviders();
            b.WebHost.ConfigureKestrel(k => k.Listen(System.Net.IPAddress.Loopback, s.Port));
            b.Services.AddHttpContextAccessor();
            b.Services.AddMcpServer(o => o.ServerInfo = new() { Name = "stilo-office", Title = "Stilo Office", Version = AppInfo.Version })
                .WithHttpTransport(o => o.Stateless = false)
                .WithTools([typeof(AppTools), typeof(ImageTools), typeof(WriterTools)])
                .WithRequestFilters(f => f
                    .AddListToolsFilter(next => async (ctx, ct) => { var r = await next(ctx, ct); r.Tools = r.Tools.Where(t => McpPermissions.IsVisible(t.Name)).ToList(); return r; })
                    .AddCallToolFilter(next => (ctx, ct) => McpPermissions.Authorize(ctx, next, ct)));
            var app = b.Build();
            app.Use(async (ctx, next) =>
            {
                // difesa da DNS rebinding: l'Origin, se presente, deve essere locale
                if (ctx.Request.Headers.Origin.Count > 0 && !(Uri.TryCreate(ctx.Request.Headers.Origin[0], UriKind.Absolute, out var o) && (o.IsLoopback)))
                { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return; }
                var h = ctx.Request.Headers.Authorization.ToString();
                var given = h.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? h[7..].Trim() : "";
                var isDock = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(DockToken));
                if (!isDock && !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(s.Token)))
                { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; ctx.Response.Headers.WWWAuthenticate = "Bearer"; return; }
                // la dock Kodinn di Stilo ha un suo token (solo in memoria, cambia a ogni avvio): chi lo presenta ha i permessi totali
                if (isDock) ctx.Items["stilo.dock"] = true;
                await next();
            });
#if DEBUG
            if (Environment.GetEnvironmentVariable("STILO_DEBUG_DOCKTOKEN_FILE") is { Length: > 0 } dbg) File.WriteAllText(dbg, DockToken);   // solo sviluppo: per provare il token della dock da fuori
#endif
            app.MapMcp("/mcp");
            await app.StartAsync();
            _app = app; LastError = null;
        }
        catch (Exception ex) { LastError = ex.Message; Console.Error.WriteLine("[Stilo.Office] Server MCP non avviato: " + ex.Message); }
        StateChanged?.Invoke();
    }

    public async Task StopAsync()
    {
        var a = _app; _app = null;
        if (a is not null) { try { await a.StopAsync(); await a.DisposeAsync(); } catch { } }
        StateChanged?.Invoke();
    }
}
