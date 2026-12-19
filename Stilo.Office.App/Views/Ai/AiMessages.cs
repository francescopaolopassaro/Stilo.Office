using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views.Ai;

/// <summary>Le bolle della chat: la richiesta dell'utente e la risposta dell'assistente.</summary>
internal static class AiMessages
{
    /// <summary>La richiesta dell'utente: bolla a destra con il gradiente indaco-viola.</summary>
    public static Control User(string text) => new Border
    {
        Background = AiTheme.Primary(), CornerRadius = new CornerRadius(18, 18, 4, 18), Padding = new Thickness(13, 9),
        HorizontalAlignment = HorizontalAlignment.Right, MaxWidth = 300, BoxShadow = AiTheme.Shadow(30, 10, 3),
        Child = new SelectableTextBlock { Text = text, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, FontSize = 14, LineHeight = 20 },
    };

    /// <summary>Il nome leggibile di uno strumento («Leggo un file», «Stilo Office: list documents»...).</summary>
    public static string ToolTitle(string name)
    {
        var stilo = name.IndexOf("stilo-office", StringComparison.OrdinalIgnoreCase);
        if (stilo >= 0)
        {
            var tail = name.Contains("__") ? name[(name.LastIndexOf("__", StringComparison.Ordinal) + 2)..] : name;
            return Loc.T("ia.tool.stilo", tail.Replace('_', ' '));
        }
        var key = name switch
        {
            "read_file" => "ia.tool.read",
            "write_file" => "ia.tool.write",
            "replace_in_file" or "notebook_edit" => "ia.tool.edit",
            "run_shell" => "ia.tool.shell",
            "glob" or "grep" => "ia.tool.search",
            "web_search" or "web_fetch" or "http_request" or "browser" => "ia.tool.web",
            _ => null,
        };
        return key is null ? Loc.T("ia.chat.tool", name.Replace('_', ' ')) : Loc.T(key);
    }

    /// <summary>Un colore per tipo di passaggio, così il filo del lavoro si legge a colpo d'occhio.</summary>
    public static Color ToolColor(string name) => name switch
    {
        "read_file" or "glob" or "grep" => AiTheme.Blue,
        "write_file" or "replace_in_file" or "notebook_edit" => AiTheme.Amber,
        "run_shell" => AiTheme.Teal,
        "web_search" or "web_fetch" or "http_request" or "browser" => AiTheme.Pink,
        _ => name.Contains("stilo-office", StringComparison.OrdinalIgnoreCase) ? AiTheme.Violet : AiTheme.Indigo,
    };
}

/// <summary>Un passaggio del lavoro dell'assistente: ruota finché lavora, poi diventa una spunta verde o una croce rossa.</summary>
internal sealed class ToolCard : Border
{
    private readonly ContentControl _icon = new() { Width = 20, Height = 20, VerticalAlignment = VerticalAlignment.Center };
    private readonly Color _color;

    public ToolCard(string toolName, string detail)
    {
        _color = AiMessages.ToolColor(toolName);
        CornerRadius = new CornerRadius(12); Padding = new Thickness(10, 8);
        Background = AiTheme.Tint(_color, 20); BorderBrush = AiTheme.Tint(_color, 70); BorderThickness = new Thickness(1);
        _icon.Content = new ArcSpinner(18) { Brush = new SolidColorBrush(_color) };

        var texts = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock { Text = AiMessages.ToolTitle(toolName), FontWeight = FontWeight.SemiBold, FontSize = 13, Foreground = AiTheme.Ink, TextTrimming = TextTrimming.CharacterEllipsis });
        if (detail.Length > 0)
            texts.Children.Add(new TextBlock { Text = detail, FontFamily = AiTheme.Mono, FontSize = 11, Foreground = AiTheme.Muted, TextTrimming = TextTrimming.CharacterEllipsis });

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
        grid.Children.Add(_icon);
        Grid.SetColumn(texts, 1); grid.Children.Add(texts);
        Child = grid;
    }

    /// <summary>Il passaggio è finito: spunta verde (o croce rossa se non ha funzionato) e riquadro più sobrio.</summary>
    public void Complete(bool ok)
    {
        var color = ok ? AiTheme.Green : AiTheme.Red;
        Background = AiTheme.Tint(color, 16); BorderBrush = AiTheme.Tint(color, 60);
        _icon.Content = new Border
        {
            Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(color),
            Child = new TextBlock { Text = ok ? "✓" : "✕", Foreground = Brushes.White, FontSize = 11, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
    }
}

/// <summary>
/// La risposta dell'assistente: avatar a sinistra e, a destra, in ordine, il testo (Markdown) e i passaggi con i loro stati.
/// Finché lavora mostra una riga di stato con il throbber e il tempo trascorso. Il testo in arrivo si ridisegna al più ogni 100 ms.
/// </summary>
internal sealed class AssistantMessage : Grid
{
    private sealed class Segment { public readonly StringBuilder Text = new(); public readonly ContentControl Host = new(); public bool Dirty; }

    private readonly StackPanel _flow = new() { Spacing = 8 };
    private readonly Dictionary<string, ToolCard> _tools = new();
    private readonly List<ToolCard> _running = [];
    private readonly Border _status;
    private readonly TextBlock _statusText = new() { FontSize = 12, Foreground = AiTheme.Muted, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _elapsed = new() { FontSize = 12, Foreground = AiTheme.Muted, VerticalAlignment = VerticalAlignment.Center };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly DateTime _started = DateTime.UtcNow;
    private Segment? _current;
    private readonly List<Segment> _segments = [];
    private bool _finished;
    private int _tick;

    private readonly Action<string>? _onAnswer;
    private readonly Action? _onEdit;

    public AssistantMessage(Action<string>? onAnswer = null, Action? onEdit = null)
    {
        _onAnswer = onAnswer; _onEdit = onEdit;
        ColumnDefinitions = new ColumnDefinitions("Auto,*"); ColumnSpacing = 10;
        var avatar = AiTheme.Avatar(28); avatar.VerticalAlignment = VerticalAlignment.Top;
        Children.Add(avatar);
        Grid.SetColumn(_flow, 1); Children.Add(_flow);

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new DotsThrobber(), _statusText, _elapsed } };
        _status = new Border { Child = row, Padding = new Thickness(2, 4) };
        _flow.Children.Add(_status);
        SetStatus(Loc.T("ia.chat.thinking"));

        _timer.Tick += (_, _) => OnTick();
        _timer.Start();
    }

    public void SetStatus(string text) => _statusText.Text = text;

    private void OnTick()
    {
        Flush();
        if (++_tick % 10 == 0) _elapsed.Text = $"{(int)(DateTime.UtcNow - _started).TotalSeconds} s";
    }

    private void Insert(Control c) => _flow.Children.Insert(Math.Max(0, _flow.Children.Count - (_finished ? 0 : 1)), c);

    /// <summary>Aggiunge testo (in arrivo a pezzi) al segmento corrente.</summary>
    public void AppendText(string text)
    {
        if (_current is null) { _current = new Segment(); _segments.Add(_current); Insert(_current.Host); }
        _current.Text.Append(text); _current.Dirty = true;
        SetStatus(Loc.T("ia.chat.working"));
    }

    /// <summary>Un nuovo passaggio: chiude il testo fin qui e mostra la scheda in corso.</summary>
    public void AddTool(string id, string name, string detail)
    {
        Flush(); _current = null;
        var card = new ToolCard(name, detail);
        _tools[id] = card; _running.Add(card);
        Insert(card);
        SetStatus(AiMessages.ToolTitle(name));
    }

    public void CompleteTool(string? id, bool ok)
    {
        ToolCard? card = null;
        if (id is not null && _tools.TryGetValue(id, out var c)) card = c;
        else if (_running.Count > 0) card = _running[0];
        if (card is null) return;
        card.Complete(ok); _running.Remove(card);
        SetStatus(Loc.T("ia.chat.thinking"));
    }

    private void Flush()
    {
        if (_current is { Dirty: true } s) { s.Host.Content = MiniMarkdown.Render(s.Text.ToString(), _onAnswer, _onEdit, streaming: !_finished); s.Dirty = false; }
    }

    /// <summary>Risposta completa: toglie la riga di stato e aggiunge i token e il tempo impiegato.</summary>
    public void Finish(string finalText, long tokens, bool hadText)
    {
        if (!hadText && _current is null && finalText.Length > 0) AppendText(finalText);
        End();
        var meta = tokens > 0 ? Loc.T("ia.chat.meta", tokens.ToString("N0"), ((int)(DateTime.UtcNow - _started).TotalSeconds).ToString()) : "";
        if (meta.Length > 0) _flow.Children.Add(new TextBlock { Text = meta, FontSize = 11, Foreground = AiTheme.Muted });
    }

    public void Fail(string message)
    {
        End();
        _flow.Children.Add(new Border
        {
            Background = AiTheme.Tint(AiTheme.Red, 16), BorderBrush = AiTheme.Tint(AiTheme.Red, 60), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 8),
            Child = new TextBlock { Text = message, Foreground = AiTheme.RedBrush, TextWrapping = TextWrapping.Wrap, FontSize = 13 },
        });
    }

    public void Stopped() { End(); _flow.Children.Add(new TextBlock { Text = Loc.T("ia.chat.stopped"), FontSize = 12, Foreground = AiTheme.Muted }); }

    private void End()
    {
        _timer.Stop(); _finished = true;
        foreach (var seg in _segments) { seg.Host.Content = MiniMarkdown.Render(seg.Text.ToString(), _onAnswer, _onEdit, streaming: false); seg.Dirty = false; }   // ora le schede diventano cliccabili
        _flow.Children.Remove(_status);
        foreach (var card in _running.ToList()) card.Complete(true);   // un passaggio senza esito esplicito si considera concluso
        _running.Clear();
    }
}
