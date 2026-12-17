using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views.Calendar;

/// <summary>Azioni condivise: apertura di link e documenti collegati, finestre di scelta.</summary>
public static class CalActions
{
    /// <summary>Impostata dalla finestra principale: apre il documento in Stilo Office (nuova tab) se il formato è supportato.</summary>
    public static Func<string, bool>? OpenInApp { get; set; }

    public static string NormalizeLink(string link)
    {
        link = (link ?? "").Trim();
        if (link == "") return "";
        if (link.Contains("://") || link.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) return link;
        return "https://" + link;
    }

    public static bool IsSafeLink(string link) =>
        Uri.TryCreate(link, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" or "mailto";

    public static void OpenLink(string link)
    {
        link = NormalizeLink(link);
        if (!IsSafeLink(link)) return;
        try { Process.Start(new ProcessStartInfo(link) { UseShellExecute = true }); }
        catch (Exception ex) { Console.Error.WriteLine("[Stilo.Office] Link: " + ex.Message); }
    }

    /// <summary>Apre il documento: in Stilo Office se supportato, altrimenti con il programma predefinito del sistema.</summary>
    public static bool OpenDocument(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
        try
        {
            if (FileFormats.IsSupported(path) && OpenInApp?.Invoke(path) == true) return true;
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) { Console.Error.WriteLine("[Stilo.Office] Documento: " + ex.Message); return false; }
    }

    /// <summary>Finestra con un messaggio e alcuni pulsanti; restituisce l'indice premuto (-1 se chiusa).</summary>
    public static async Task<int> ChooseAsync(Window owner, string title, string message, params string[] buttons)
    {
        var result = -1;
        var win = new Window
        {
            Title = title, Width = 420, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = CalUi.Panel,
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        for (var i = 0; i < buttons.Length; i++)
        {
            var idx = i;
            var b = new Button { Content = buttons[i], Padding = new Thickness(14, 7), MinWidth = 90 };
            b.Click += (_, _) => { result = idx; win.Close(); };
            row.Children.Add(b);
        }
        win.Content = new StackPanel
        {
            Margin = new Thickness(24), Spacing = 18,
            Children = { new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = CalUi.Ink }, row },
        };
        await win.ShowDialog(owner);
        return result;
    }
}

/// <summary>Attività in corso di trascinamento dall'elenco verso il calendario (stesso processo).</summary>
internal static class CalDrag
{
    public static Guid? TaskId;
    public static string Title = "";
    public static string Color = "";
}
