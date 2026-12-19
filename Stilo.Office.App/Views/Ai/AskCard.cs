using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views.Ai;

/// <summary>
/// La domanda di un passo del processo «human in the loop»: l'assistente scrive un blocco <c>ask</c> con la domanda e 2-4 opzioni,
/// la dock lo disegna come una scheda colorata e il lavoro riparte solo quando l'utente sceglie (o scrive un'altra risposta).
/// </summary>
internal static class AskCard
{
    private static readonly Color[] Accents = [AiTheme.Indigo, AiTheme.Pink, AiTheme.Teal, AiTheme.Amber];

    /// <summary>Legge il blocco; se il JSON è rotto ne estrae lo stesso domanda e opzioni. Null solo se non c'è davvero una domanda.</summary>
    public static Control? TryBuild(string json, Action<string>? answer)
    {
        try
        {
            using var doc = LooseJson.Parse(json);
            var root = doc.RootElement;
            var question = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("question", out var q) ? Flatten(q) : null;
            var options = new List<(string Label, string Desc)>();
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("options", out var os) && os.ValueKind == JsonValueKind.Array)
                foreach (var o in os.EnumerateArray())
                {
                    if (o.ValueKind == JsonValueKind.String) { options.Add((o.GetString() ?? "", "")); continue; }
                    var label = o.ValueKind == JsonValueKind.Object && o.TryGetProperty("label", out var l) ? Flatten(l) : null;
                    if (!string.IsNullOrWhiteSpace(label)) options.Add((label!, o.TryGetProperty("description", out var d) ? Flatten(d) : ""));
                }
            if (!string.IsNullOrWhiteSpace(question) && options.Count > 0) return Build(question!, options, answer);
        }
        catch (JsonException) { /* JSON rotto: si prova l'estrazione a mano */ }
        return TryBuildLoose(json, answer);
    }

    /// <summary>Un valore qualunque (testo, lista, oggetto con «children») diventa testo semplice.</summary>
    private static string Flatten(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => e.GetString() ?? "",
        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => e.ToString(),
        JsonValueKind.Array => string.Join(" · ", e.EnumerateArray().Select(Flatten).Where(s => s.Length > 0)),
        JsonValueKind.Object => e.TryGetProperty("children", out var c) ? Flatten(c)
            : string.Join(" · ", e.EnumerateObject().Where(p => p.Name is not ("alignment" or "align" or "type" or "style")).Select(p => Flatten(p.Value)).Where(s => s.Length > 0)),
        _ => "",
    };

    private static readonly Regex StringLiteral = new(@"""((?:[^""\\]|\\.)*)""", RegexOptions.Compiled);

    /// <summary>Estrae domanda, etichette e descrizioni anche da JSON con parentesi sbilanciate o campi nel posto sbagliato.</summary>
    private static Control? TryBuildLoose(string text, Action<string>? answer)
    {
        var q = Regex.Match(text, @"[""']?question[""']?\s*:\s*""((?:[^""\\]|\\.)*)""");
        if (!q.Success) return null;
        var labels = Regex.Matches(text, @"[""']?label[""']?\s*:\s*""((?:[^""\\]|\\.)*)""");
        if (labels.Count == 0) return null;
        var options = new List<(string, string)>();
        for (var i = 0; i < labels.Count; i++)
        {
            var from = labels[i].Index + labels[i].Length;
            var to = i + 1 < labels.Count ? labels[i + 1].Index : text.Length;
            var parts = new List<string>();
            foreach (Match m in StringLiteral.Matches(text[from..to]))
            {
                var after = text[(from + m.Index + m.Length)..to].TrimStart();
                if (after.StartsWith(':')) continue;                                   // è il nome di un campo, non un valore
                var v = Regex.Unescape(m.Groups[1].Value).Trim();
                if (v.Length == 0 || v is "left" or "right" or "center" or "children" or "description") continue;
                parts.Add(v);
            }
            options.Add((Regex.Unescape(labels[i].Groups[1].Value), string.Join(" · ", parts)));
        }
        return Build(Regex.Unescape(q.Groups[1].Value), options, answer);
    }

    private static Control Build(string question, List<(string Label, string Desc)> options, Action<string>? answer)
    {
        var stack = new StackPanel { Spacing = 8 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        head.Children.Add(new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = AiTheme.Signature(),
            Child = new TextBlock { Text = "?", Foreground = Brushes.White, FontWeight = FontWeight.Bold, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        });
        head.Children.Add(new TextBlock { Text = Loc.T("ia.ask.title"), FontWeight = FontWeight.Bold, FontSize = 11, Foreground = AiTheme.Muted, VerticalAlignment = VerticalAlignment.Center, LetterSpacing = 1.2 });
        stack.Children.Add(head);
        stack.Children.Add(new SelectableTextBlock { Text = question, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = AiTheme.Ink, TextWrapping = TextWrapping.Wrap, LineHeight = 21 });

        var card = new Border
        {
            Background = Brushes.White, BorderBrush = AiTheme.Tint(AiTheme.Indigo, 90), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(16), Padding = new Thickness(14),
            BoxShadow = AiTheme.Shadow(34, 16, 4), Child = stack,
        };
        var done = false;
        string? selected = null; Border? selectedBorder = null; Color selectedColor = default;
        var confirm = new Button
        {
            IsEnabled = false, Opacity = 0.45, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
            Background = AiTheme.Primary(), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 9),
            Content = new TextBlock { Text = "✓ " + Loc.T("ia.ask.confirm"), Foreground = Brushes.White, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
        };
        void Choose(string text, Border? picked)
        {
            if (done) return; done = true;
            foreach (var c in stack.Children.OfType<Border>().Where(b => b.Tag as string == "opt")) { c.Opacity = ReferenceEquals(c, picked) ? 1 : 0.4; c.Cursor = Cursor.Default; }
            if (picked is not null) { picked.Background = AiTheme.Tint(AiTheme.Green, 30); picked.BorderBrush = AiTheme.Tint(AiTheme.Green, 150); }
            foreach (var c in stack.Children.OfType<Control>().Where(c => c.Tag as string is "free" or "confirm")) c.IsVisible = false;
            card.BorderBrush = AiTheme.Tint(AiTheme.Green, 140);
            stack.Children.Add(new TextBlock { Text = "✓ " + Loc.T("ia.ask.chosen", text), FontSize = 12, Foreground = AiTheme.GreenBrush, TextWrapping = TextWrapping.Wrap });
            answer?.Invoke(text);
        }
        void Select(string text, Border opt, Color color)
        {
            if (done) return;
            if (selectedBorder is not null) { selectedBorder.Background = AiTheme.Tint(selectedColor, 16); selectedBorder.BorderThickness = new Thickness(1); }
            selected = text; selectedBorder = opt; selectedColor = color;
            opt.Background = AiTheme.Tint(color, 46); opt.BorderThickness = new Thickness(2);
            confirm.IsEnabled = true; confirm.Opacity = 1;
        }
        confirm.Tag = "confirm";
        confirm.Click += (_, _) => { if (selected is not null) Choose(selected, selectedBorder); };

        for (var i = 0; i < options.Count; i++)
        {
            var (label, desc) = options[i]; var color = Accents[i % Accents.Length];
            var badge = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(9), Background = AiTheme.Gradient(color, Color.FromArgb(255, (byte)Math.Max(0, color.R - 45), (byte)Math.Max(0, color.G - 45), (byte)Math.Max(0, color.B - 25))),
                VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock { Text = ((char)('A' + i)).ToString(), Foreground = Brushes.White, FontWeight = FontWeight.Bold, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            var texts = new StackPanel { Spacing = 2 };
            texts.Children.Add(new TextBlock { Text = label, FontWeight = FontWeight.SemiBold, FontSize = 14, Foreground = AiTheme.Ink, TextWrapping = TextWrapping.Wrap });
            if (desc.Length > 0) texts.Children.Add(new TextBlock { Text = desc, FontSize = 12, Foreground = AiTheme.Muted, TextWrapping = TextWrapping.Wrap });
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
            row.Children.Add(badge); Grid.SetColumn(texts, 1); row.Children.Add(texts);
            var opt = new Border
            {
                Tag = "opt", Padding = new Thickness(10, 8), CornerRadius = new CornerRadius(12), Cursor = new Cursor(StandardCursorType.Hand),
                Background = AiTheme.Tint(color, 16), BorderBrush = AiTheme.Tint(color, 70), BorderThickness = new Thickness(1), Child = row,
            };
            var text = label;
            opt.PointerPressed += (_, _) => Select(text, opt, color);
            opt.PointerEntered += (_, _) => { if (!done && !ReferenceEquals(selectedBorder, opt)) opt.Background = AiTheme.Tint(color, 34); };
            opt.PointerExited += (_, _) => { if (!done && !ReferenceEquals(selectedBorder, opt)) opt.Background = AiTheme.Tint(color, 16); };
            stack.Children.Add(opt);
        }

        stack.Children.Add(confirm);
        var box = new TextBox { PlaceholderText = Loc.T("ia.ask.other"), CornerRadius = new CornerRadius(12), FontSize = 13 };
        var send = new Button { Content = AiTheme.SendArrow(15), Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = AiTheme.Primary(), Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
        void SendFree() { var t = box.Text?.Trim(); if (!string.IsNullOrEmpty(t)) Choose(t, null); }
        send.Click += (_, _) => SendFree();
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; SendFree(); } };
        var free = new Grid { Tag = "free", ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6, Margin = new Thickness(0, 2, 0, 0) };
        free.Children.Add(box); Grid.SetColumn(send, 1); free.Children.Add(send);
        stack.Children.Add(free);
        return card;
    }
}
