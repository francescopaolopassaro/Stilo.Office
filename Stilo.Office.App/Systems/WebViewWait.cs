using Avalonia.Controls;

namespace Stilo.Office.App.Systems;

/// <summary>Attesa che l'adapter di una <see cref="NativeWebView"/> sia pronto prima di navigare.</summary>
public static class WebViewWait
{
    public static async Task WaitForAdapterAsync(NativeWebView webView, TimeSpan timeout)
    {
        if (webView.AdapterInfo is not null) return;

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<WebViewAdapterEventArgs>? handler = null;
        handler = (_, _) =>
        {
            webView.AdapterCreated -= handler;
            tcs.TrySetResult();
        };
        webView.AdapterCreated += handler;
        try
        {
            await Task.WhenAny(tcs.Task, Task.Delay(timeout));
        }
        finally
        {
            webView.AdapterCreated -= handler;
        }
    }
}
