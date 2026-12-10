using System.Net;
using System.Net.Sockets;
using System.Text;
using Avalonia.Controls;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.FileProviders;
using Stilo.Office.App.Systems;

namespace Stilo.Office.Blazor;

/// <summary>
/// Avvia l'host Blazor dentro il <see cref="NativeWebView"/> di Avalonia:
/// 1) server HTTP locale (127.0.0.1:porta) che serve gli asset statici tramite
///    <see cref="OfficeWebViewManager.TryServe"/> (wwwroot, _framework/blazor.webview.js,
///    _content/Stilo.*/*) — il WebView di Avalonia non può intercettare le richieste,
///    quindi si usa un vero server (vedi FASI-PROGETTO §3.6);
/// 2) <see cref="OfficeWebViewManager"/> per il protocollo IPC di Blazor;
/// 3) boot del componente radice e navigazione alla host page.
/// </summary>
public sealed class BlazorHost
{
    private readonly NativeWebView _webView;
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private OfficeWebViewManager? _manager;
    private Uri _origin = new("http://127.0.0.1:0/");

    public BlazorHost(NativeWebView webView) => _webView = webView;

    public Uri Origin => _origin;

    public async Task StartAsync()
    {
        // Porta libera scelta dal kernel.
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        _origin = new Uri($"http://127.0.0.1:{port}/");

        var wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        Directory.CreateDirectory(wwwroot);
        var fileProvider = new PhysicalFileProvider(wwwroot);

        _manager = new OfficeWebViewManager(AppServices.Services, _webView, _origin, fileProvider, "index.html");

        // Contenuti statici accessibili anche fuori dalle richieste HTTP (dizionari Maestro).
        StaticContent.Resolver = path =>
        {
            var uri = new Uri(_origin, path).ToString();
            return _manager.TryServe(uri, allowFallbackOnHostPage: false, out _, out _, out var stream, out _)
                ? stream
                : null;
        };

        StartServer(port);

        await _manager.AddRootComponentAsync(typeof(Components.OfficeApp), "#app", ParameterView.Empty);
        _manager.Navigate("");
    }

    public void Stop()
    {
        _cts?.Cancel();
        try { _listener?.Stop(); } catch { /* ignora */ }
        try { _manager?.DisposeAsync().AsTask().GetAwaiter().GetResult(); } catch { /* ignora */ }
    }

    // ---------------------------------------------------------------- server HTTP

    private void StartServer(int port)
    {
        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        var token = _cts.Token;
        _ = Task.Run(() => AcceptLoopAsync(token), token);
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener!.AcceptTcpClientAsync(ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception) { break; }

            _ = Task.Run(() => HandleAsync(client, ct), ct);
        }
    }

    private async Task HandleAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                client.NoDelay = true;
                client.ReceiveTimeout = 10_000;
                var stream = client.GetStream();

                var request = await ReadRequestAsync(stream, ct);
                if (request is null) return;
                var (method, rawTarget) = request.Value;

                if (method is not ("GET" or "HEAD"))
                {
                    Console.WriteLine($"[Stilo.Office] HTTP {method} {rawTarget} -> 405");
                    await WriteStatusAsync(stream, 405, "Method Not Allowed", ct);
                    return;
                }

                var path = Uri.UnescapeDataString(rawTarget.Split('?')[0].Split('#')[0]);
                if (string.IsNullOrEmpty(path) || path == "/") path = "/index.html";

                var absolute = new Uri(_origin, path).ToString();
                var isHead = method == "HEAD";

                var served = _manager!.TryServe(absolute, allowFallbackOnHostPage: false,
                    out var status, out var message, out var content, out var headers);

                // Nota: TryServe può ritornare true costruendo comunque una risposta 404:
                // si valuta quindi lo status, non solo il valore di ritorno.
                if (!served || status != 200)
                {
                    content?.Dispose();

                    // blazor.modules.json: se l'SDK non l'ha generato, rispondi con un elenco
                    // vuoto invece di fallire l'avvio di Blazor.
                    if (path.Contains("_framework/", StringComparison.Ordinal) && path.EndsWith(".json", StringComparison.Ordinal))
                    {
                        var empty = Encoding.UTF8.GetBytes("[]");
                        Console.WriteLine($"[Stilo.Office] HTTP GET {path} -> 200 (fallback [])");
                        await WriteResponseAsync(stream, 200, "OK",
                            new Dictionary<string, string> { ["content-type"] = "application/json; charset=utf-8" },
                            empty, isHead, ct);
                        return;
                    }

                    // Percorsi "puliti" senza estensione → SPA: fallback alla host page.
                    var fallback = !Path.HasExtension(path);
                    served = fallback && _manager.TryServe(absolute, allowFallbackOnHostPage: true,
                        out status, out message, out content, out headers);

                    if (!served || status != 200)
                    {
                        content?.Dispose();
                        Console.WriteLine($"[Stilo.Office] HTTP GET {path} -> 404");
                        await WriteStatusAsync(stream, 404, "Not Found", ct);
                        return;
                    }
                }

                Console.WriteLine($"[Stilo.Office] HTTP GET {path} -> {status}");

                using (content)
                {
                    using var ms = new MemoryStream();
                    await content.CopyToAsync(ms, ct);
                    await WriteResponseAsync(stream, status, message, headers, ms.ToArray(), isHead, ct);
                }
            }
            catch (OperationCanceledException) { /* chiusura */ }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[Stilo.Office] HTTP: " + ex.Message);
            }
        }
    }

    private static async Task<(string Method, string Target)?> ReadRequestAsync(NetworkStream stream, CancellationToken ct)
    {
        var buffer = new byte[4096];
        using var ms = new MemoryStream();
        while (ms.Length < 16 * 1024)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct);
            if (read <= 0) return null;
            ms.Write(buffer, 0, read);
            var text = Encoding.ASCII.GetString(ms.GetBuffer(), 0, (int)ms.Length);
            if (text.Contains("\r\n\r\n", StringComparison.Ordinal)) break;
        }

        var head = Encoding.ASCII.GetString(ms.ToArray());
        var line = head.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (line is null) return null;
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return null;
        return (parts[0].ToUpperInvariant(), parts[1]);
    }

    private static async Task WriteStatusAsync(NetworkStream stream, int status, string message, CancellationToken ct)
    {
        var head = $"HTTP/1.1 {status} {message}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head), ct);
    }

    private static async Task WriteResponseAsync(
        NetworkStream stream,
        int status,
        string message,
        IDictionary<string, string> headers,
        byte[] body,
        bool isHead,
        CancellationToken ct)
    {
        var sb = new StringBuilder();
        sb.Append($"HTTP/1.1 {status} {(string.IsNullOrEmpty(message) ? "OK" : message)}\r\n");
        foreach (var kv in headers)
        {
            if (kv.Key.Equals("content-length", StringComparison.OrdinalIgnoreCase)) continue;
            sb.Append(kv.Key).Append(": ").Append(kv.Value).Append("\r\n");
        }
        sb.Append("Content-Length: ").Append(body.Length).Append("\r\n");
        sb.Append("Cache-Control: no-cache\r\n");
        sb.Append("Connection: close\r\n\r\n");

        await stream.WriteAsync(Encoding.ASCII.GetBytes(sb.ToString()), ct);
        if (!isHead && body.Length > 0)
        {
            await stream.WriteAsync(body, ct);
        }
    }
}
