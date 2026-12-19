using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;

namespace Stilo.Office.App.Views.Ai;

/// <summary>
/// Il Markdown delle risposte, reso con controlli nativi: titoli, paragrafi, elenchi, <c>codice</c> in riga, blocchi di codice,
/// **grassetto** e *corsivo*. Volutamente piccolo: non è un motore Markdown completo (niente tabelle né immagini), ma copre
/// ciò che un assistente scrive di solito, e un testo che non capisce lo mostra com'è.
/// </summary>
internal static class MiniMarkdown
{
    private static readonly Regex Inline = new(@"(\*\*[^*\n]+\*\*|`[^`\n]+`|\*[^*\n]+\*)", RegexOptions.Compiled);
    private static readonly Regex Bullet = new(@"^\s*(?:[-*•]|\d+[.)])\s+(.*)$", RegexOptions.Compiled);

    public static Control Render(string markdown, Action<string>? onAnswer = null, Action? onEdit = null, bool streaming = false)
    {
        var root = new StackPanel { Spacing = 6 };
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var para = new List<string>();
        void FlushParagraph()
        {
            if (para.Count == 0) return;
            root.Children.Add(Text(string.Join("\n", para), 14, FontWeight.Normal));
            para.Clear();
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                FlushParagraph();
                var lang = line.Trim().TrimStart('`').Trim();
                var code = new List<string>();
                for (i++; i < lines.Length && !lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal); i++) code.Add(lines[i]);
                var body = string.Join("\n", code);
                if (streaming && lang is "ask" or "plan" or "review") { root.Children.Add(Pending()); continue; }
                root.Children.Add((lang switch { "ask" => AskCard.TryBuild(body, onAnswer), "plan" => HitlCards.TryBuildPlan(body, onAnswer, onEdit), "review" => HitlCards.TryBuildReview(body, onAnswer), _ => null }) ?? CodeBlock(body, lang));
                continue;
            }
            if (line.Trim().Length == 0) { FlushParagraph(); continue; }

            // Il modello a volte scrive la domanda o il piano come JSON «nudo», senza il blocco ```ask: si riconosce lo stesso.
            var bare = line.TrimStart();
            if (bare.StartsWith('{') && Regex.IsMatch(bare, @"[""']?(question|steps)[""']?\s*:"))
            {
                FlushParagraph();
                var raw = new List<string> { line };
                for (var k = i + 1; k < lines.Length && lines[k].Trim().Length > 0; k++) raw.Add(lines[k]);
                var json = string.Join("\n", raw);
                var isAsk = Regex.IsMatch(bare, @"[""']?question[""']?\s*:");
                if (streaming) { root.Children.Add(Pending()); i += raw.Count - 1; continue; }
                var card = isAsk ? AskCard.TryBuild(json, onAnswer) : HitlCards.TryBuildPlan(json, onAnswer, onEdit);
                if (card is not null) { root.Children.Add(card); i += raw.Count - 1; continue; }
            }

            var heading = Regex.Match(line, @"^(#{1,4})\s+(.*)$");
            if (heading.Success)
            {
                FlushParagraph();
                var level = heading.Groups[1].Length;
                root.Children.Add(Text(heading.Groups[2].Value, level == 1 ? 18 : level == 2 ? 16 : 15, FontWeight.SemiBold));
                continue;
            }
            var bullet = Bullet.Match(line);
            if (bullet.Success)
            {
                FlushParagraph();
                var number = Regex.Match(line, @"^\s*(\d+)[.)]");
                var marker = new TextBlock { Text = number.Success ? number.Groups[1].Value + "." : "•", Foreground = new SolidColorBrush(AiTheme.Indigo), FontWeight = FontWeight.Bold, Width = 18, VerticalAlignment = VerticalAlignment.Top };
                var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(4, 0, 0, 0) };
                grid.Children.Add(marker);
                var text = Text(bullet.Groups[1].Value, 14, FontWeight.Normal); Grid.SetColumn(text, 1); grid.Children.Add(text);
                root.Children.Add(grid);
                continue;
            }
            para.Add(line);
        }
        FlushParagraph();
        return root;
    }

    private static Control Pending() => new TextBlock { Text = "…", FontSize = 18, Foreground = AiTheme.Muted };

    private static SelectableTextBlock Text(string text, double size, FontWeight weight)
    {
        var block = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, FontSize = size, FontWeight = weight, Foreground = AiTheme.Ink, LineHeight = size * 1.45 };
        var pos = 0;
        foreach (Match m in Inline.Matches(text))
        {
            if (m.Index > pos) block.Inlines!.Add(new Run(text[pos..m.Index]));
            var token = m.Value;
            if (token.StartsWith("**", StringComparison.Ordinal)) block.Inlines!.Add(new Run(token[2..^2]) { FontWeight = FontWeight.Bold });
            else if (token[0] == '`') block.Inlines!.Add(new Run(token[1..^1]) { FontFamily = AiTheme.Mono, Foreground = new SolidColorBrush(Color.Parse("#7C3AED")), Background = AiTheme.Tint(AiTheme.Violet, 26) });
            else block.Inlines!.Add(new Run(token[1..^1]) { FontStyle = FontStyle.Italic });
            pos = m.Index + m.Length;
        }
        if (pos < text.Length) block.Inlines!.Add(new Run(text[pos..]));
        return block;
    }

    private static Control CodeBlock(string code, string lang)
    {
        var stack = new StackPanel { Spacing = 4 };
        if (lang.Length > 0) stack.Children.Add(new TextBlock { Text = lang, FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#94A3B8")) });
        stack.Children.Add(new SelectableTextBlock { Text = code, FontFamily = AiTheme.Mono, FontSize = 12.5, Foreground = new SolidColorBrush(Color.Parse("#E2E8F0")), TextWrapping = TextWrapping.Wrap });
        return new Border { Background = new SolidColorBrush(Color.Parse("#0F172A")), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9), Child = stack };
    }
}
