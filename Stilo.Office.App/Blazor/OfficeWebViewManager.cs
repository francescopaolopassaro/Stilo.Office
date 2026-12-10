using System.Text.Json;
using Avalonia.Controls;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebView;
using Microsoft.Extensions.FileProviders;

namespace Stilo.Office.Blazor;

/// <summary>
/// Sottoclasse di <see cref="WebViewManager"/>: collega il protocollo IPC di Blazor
/// (prefisso "__bwv:", vedi FASI-PROGETTO §3.6) al controllo <see cref="NativeWebView"/> di Avalonia.
/// </summary>
/// <remarks>
/// Trasporto:
/// JS → .NET: il bridge chiama <c>window.external.sendMessage</c> (shim nell'index.html che
///           invoca <c>invokeCSharpAction</c>, iniettato dal WebView di Avalonia) → evento
///           <see cref="NativeWebView.WebMessageReceived"/> → <see cref="MessageReceived"/>.
/// .NET → JS: <see cref="SendMessage"/> → coda ordinata di <c>InvokeScript</c> che chiama
///           <c>window.__blazorReceive</c> (callback registrata dal bridge con
///           <c>window.external.receiveMessage</c>).
/// </remarks>
public sealed class OfficeWebViewManager : WebViewManager
{
    private readonly NativeWebView _webView;
    private readonly Uri _origin;
    private readonly object _sendGate = new();
    private Task _sendQueue = Task.CompletedTask;

    public OfficeWebViewManager(
        IServiceProvider services,
        NativeWebView webView,
        Uri origin,
        IFileProvider fileProvider,
        string hostPageRelativePath)
        : base(services, InlineDispatcher.Instance, origin, fileProvider, new JSComponentConfigurationStore(), hostPageRelativePath)
    {
        _webView = webView;
        _origin = origin;
        _webView.WebMessageReceived += OnWebMessageReceived;
    }

    /// <summary>
    /// Usato dal server HTTP locale per rispondere alle richieste del WebView con i contenuti
    /// statici gestiti da <see cref="WebViewManager"/> (wwwroot, _framework, _content dei pacchetti).
    /// </summary>
    public bool TryServe(
        string absoluteUri,
        bool allowFallbackOnHostPage,
        out int statusCode,
        out string statusMessage,
        out Stream content,
        out IDictionary<string, string> headers)
        => TryGetResponseContent(absoluteUri, allowFallbackOnHostPage, out statusCode, out statusMessage, out content, out headers);

    private void OnWebMessageReceived(object? sender, WebMessageReceivedEventArgs e)
    {
        // Origine: accetta solo messaggi dalla nostra pagina (il JS remoto non deve poter
        // comandare il lato .NET).
        var source = _webView.Source;
        if (source is null || !_origin.IsBaseOf(source)) return;
        MessageReceived(source, e.Body);
    }

    protected override void NavigateCore(Uri absoluteUri) =>
        Avalonia.Threading.Dispatcher.UIThread.Post(() => _webView.Navigate(absoluteUri));

    protected override void SendMessage(string message)
    {
        // "message" è già nel formato "__bwv:<json>" (IpcCommon.Serialize).
        var script = "window.__blazorReceive&&window.__blazorReceive(" + JsonSerializer.Serialize(message) + ")";
        lock (_sendGate)
        {
            // Coda ordinata: i batch di rendering devono arrivare in sequenza.
            _sendQueue = _sendQueue
                .ContinueWith(_ => DeliverAsync(script), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default)
                .Unwrap();
        }
    }

    private async Task DeliverAsync(string script)
    {
        try
        {
            await Avalonia.Threading.Dispatcher.UIThread
                .InvokeAsync(() => _webView.InvokeScript(script));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[Stilo.Office] Invio messaggio a JS fallito: " + ex.Message);
        }
    }
}
