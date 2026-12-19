using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views.Ai;

/// <summary>
/// Le schede del processo «human in the loop» disegnate dalla dock a partire dai blocchi che scrive Kodinn:
/// <c>plan</c> (il piano di lavoro a passi) e <c>review</c> (una modifica proposta, da approvare, correggere, scartare o rigenerare).
/// </summary>
internal static class HitlCards
{
    private static string? Str(JsonElement o, string name) => o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? (v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString()) : null;

    // ───────────────────────────────────────────────────────── piano ──

    public static Control? TryBuildPlan(string json, Action<string>? answer = null, Action? edit = null)
    {
        try
        {
            using var doc = LooseJson.Parse(json);
            if (!doc.RootElement.TryGetProperty("steps", out var steps) || steps.ValueKind != JsonValueKind.Array) return null;
            var items = steps.EnumerateArray().Select(s => (Title: s.ValueKind == JsonValueKind.String ? s.GetString() ?? "" : Str(s, "title") ?? "", Status: (s.ValueKind == JsonValueKind.Object ? Str(s, "status") : null)?.ToLowerInvariant() ?? "pending")).Where(x => x.Title.Length > 0).ToList();
            if (items.Count == 0) return null;

            var current = items.FindIndex(x => x.Status is "current" or "active" or "doing");
            if (current < 0) current = items.FindIndex(x => x.Status is not ("done" or "completed"));
            var number = current < 0 ? items.Count : current + 1;

            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            head.Children.Add(new TextBlock { Text = Loc.T("ia.plan.title"), FontWeight = FontWeight.Bold, FontSize = 13, Foreground = AiTheme.Ink });
            var step = new TextBlock { Text = Loc.T("ia.plan.step", number, items.Count), FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(AiTheme.Violet) };
            Grid.SetColumn(step, 1); head.Children.Add(step);

            var list = new StackPanel { Spacing = 6, Margin = new Thickness(0, 8, 0, 0) };
            for (var i = 0; i < items.Count; i++)
            {
                var (title, status) = items[i];
                var isDone = status is "done" or "completed"; var isCurrent = i == current;
                Control dot;
                if (isDone) dot = Dot(AiTheme.Green, "✓");
                else if (isCurrent) dot = new Pulse();
                else dot = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), BorderBrush = AiTheme.Line, BorderThickness = new Thickness(1.5), Child = new TextBlock { Text = (i + 1).ToString(), FontSize = 10, Foreground = AiTheme.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8 };
                row.Children.Add(dot);
                var text = new TextBlock { Text = title, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Foreground = isDone ? AiTheme.Muted : isCurrent ? AiTheme.Ink : AiTheme.Muted, FontWeight = isCurrent ? FontWeight.SemiBold : FontWeight.Normal, TextDecorations = isDone ? TextDecorations.Strikethrough : null };
                Grid.SetColumn(text, 1); row.Children.Add(text);
                if (isCurrent)
                {
                    var badge = new Border { Background = AiTheme.Tint(AiTheme.Amber, 60), CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 2), Child = new TextBlock { Text = Loc.T("ia.plan.confirm"), FontSize = 10, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#92400E")) } };
                    Grid.SetColumn(badge, 2); row.Children.Add(badge);
                }
                list.Children.Add(new Border
                {
                    Padding = new Thickness(isCurrent ? 8 : 0, isCurrent ? 6 : 0), CornerRadius = new CornerRadius(10), Child = row,
                    Background = isCurrent ? AiTheme.Tint(AiTheme.Amber, 24) : Brushes.Transparent, BorderBrush = isCurrent ? AiTheme.Tint(AiTheme.Amber, 100) : Brushes.Transparent, BorderThickness = new Thickness(1),
                });
            }
            var body = new StackPanel { Children = { head, list } };
            if (current >= 0 && answer is not null)
            {
                var done = false;
                var go = new Button
                {
                    Content = new TextBlock { Text = "✓ " + Loc.T("ia.plan.go"), FontWeight = FontWeight.SemiBold, FontSize = 12.5, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center },
                    Background = AiTheme.Primary(), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 8), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
                };
                var change = new Button
                {
                    Content = new TextBlock { Text = "✎ " + Loc.T("ia.plan.edit"), FontWeight = FontWeight.SemiBold, FontSize = 12.5, Foreground = new SolidColorBrush(AiTheme.Violet), HorizontalAlignment = HorizontalAlignment.Center },
                    Background = Brushes.White, BorderBrush = AiTheme.Tint(AiTheme.Violet, 110), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 8), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
                };
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,*"), ColumnSpacing = 6, Margin = new Thickness(0, 10, 0, 0) };
                row.Children.Add(go); Grid.SetColumn(change, 1); row.Children.Add(change);
                go.Click += (_, _) => { if (done) return; done = true; row.IsEnabled = false; row.Opacity = 0.5; answer($"[APPROVED] {Loc.T("ia.plan.approved")}"); };
                change.Click += (_, _) => edit?.Invoke();
                body.Children.Add(row);
            }
            return new Border
            {
                Background = Brushes.White, BorderBrush = AiTheme.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(12),
                BoxShadow = AiTheme.Shadow(14, 8, 2), Child = body,
            };
        }
        catch (JsonException) { return null; }
    }

    private static Border Dot(Color c, string glyph) => new()
    {
        Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = AiTheme.Tint(c, 60),
        Child = new TextBlock { Text = glyph, FontSize = 10, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(c), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
    };

    /// <summary>Il pallino ambra che pulsa del passo in attesa di conferma.</summary>
    private sealed class Pulse : Border
    {
        private readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(60) };
        private double _p;
        public Pulse()
        {
            Width = 18; Height = 18; CornerRadius = new CornerRadius(9); Background = new SolidColorBrush(AiTheme.Amber);
            Child = new TextBlock { Text = "●", FontSize = 9, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _t.Tick += (_, _) => { _p += 0.25; Opacity = 0.55 + 0.45 * (0.5 + 0.5 * Math.Sin(_p)); };
        }
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); _t.Start(); }
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { _t.Stop(); base.OnDetachedFromVisualTree(e); }
    }

    // ───────────────────────────────────────────────────── revisione ──

    public static Control? TryBuildReview(string json, Action<string>? answer)
    {
        try
        {
            using var doc = LooseJson.Parse(json);
            var r = doc.RootElement;
            var proposed = Str(r, "new") ?? Str(r, "proposal") ?? "";
            if (proposed.Length == 0) return null;
            return BuildReview(Str(r, "title"), Str(r, "location"), Str(r, "message"), int.TryParse(Str(r, "confidence"), out var c) ? Math.Clamp(c, 0, 100) : -1, Str(r, "old") ?? "", proposed, answer);
        }
        catch (JsonException) { return null; }
    }

    private static Control BuildReview(string? title, string? location, string? message, int confidence, string old, string proposed, Action<string>? answer)
    {
        var purple = AiTheme.Violet;
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Background = AiTheme.Tint(purple, 22) };
        head.Children.Add(new TextBlock { Text = "👤 " + Loc.T("ia.review.title"), FontWeight = FontWeight.Bold, FontSize = 12.5, Foreground = new SolidColorBrush(Color.Parse("#4C1D95")), Margin = new Thickness(14, 9) });
        if (!string.IsNullOrWhiteSpace(location)) { var l = new TextBlock { Text = location, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(purple), Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(l, 1); head.Children.Add(l); }

        var body = new StackPanel { Spacing = 7, Margin = new Thickness(14, 12) };
        if (!string.IsNullOrWhiteSpace(title)) body.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, FontSize = 14, Foreground = AiTheme.Ink, TextWrapping = TextWrapping.Wrap });
        if (!string.IsNullOrWhiteSpace(message)) body.Children.Add(new TextBlock { Text = message, FontSize = 12.5, Foreground = AiTheme.Muted, TextWrapping = TextWrapping.Wrap });
        if (confidence >= 0)
            body.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Left, Background = AiTheme.Tint(purple, 24), BorderBrush = AiTheme.Tint(purple, 80), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(9, 2),
                Child = new TextBlock { Text = Loc.T("ia.review.confidence", confidence), FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Color.Parse("#6D28D9")) } });
        body.Children.Add(new TextBlock { Text = Loc.T("ia.review.proposal").ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeight.SemiBold, Foreground = AiTheme.Muted, LetterSpacing = 1.1, Margin = new Thickness(0, 4, 0, 0) });
        if (old.Length > 0) body.Children.Add(DiffBox(old, AiTheme.Red, removed: true));
        body.Children.Add(DiffBox(proposed, AiTheme.Green, removed: false));

        var note = new TextBox { PlaceholderText = Loc.T("ia.review.notehint"), CornerRadius = new CornerRadius(10), FontSize = 12.5, Background = AiTheme.Surface };
        body.Children.Add(new StackPanel { Spacing = 3, Margin = new Thickness(0, 6, 0, 0), Children = { new TextBlock { Text = Loc.T("ia.review.note"), FontSize = 11, Foreground = AiTheme.Muted }, note } });

        var status = new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, IsVisible = false };
        var actions = new StackPanel { Spacing = 6 };
        var card = new Border { Background = Brushes.White, BorderBrush = AiTheme.Tint(purple, 110), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(14), ClipToBounds = true, BoxShadow = AiTheme.Shadow(34, 16, 4) };
        var done = false;
        void Decide(string tag, string textKey, Color color, bool needNote)
        {
            if (done) return;
            var n = note.Text?.Trim() ?? "";
            if (needNote && n.Length == 0) { note.Focus(); note.BorderBrush = new SolidColorBrush(AiTheme.Amber); return; }
            done = true;
            actions.IsEnabled = false; note.IsEnabled = false;
            card.BorderBrush = AiTheme.Tint(color, 140);
            status.Text = Loc.T("ia.review.sent", Loc.T(textKey)); status.Foreground = new SolidColorBrush(color); status.IsVisible = true;
            answer?.Invoke($"[{tag}] {Loc.T(textKey)}" + (n.Length > 0 ? " — " + n : ""));
        }

        Button Pill(string text, Color color, bool primary, Action click)
        {
            var b = new Button
            {
                Content = new TextBlock { Text = text, FontWeight = FontWeight.SemiBold, FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Center, Foreground = primary ? Brushes.White : new SolidColorBrush(color) },
                Background = primary ? AiTheme.Primary() : Brushes.White, BorderBrush = AiTheme.Tint(color, (byte)(primary ? 0 : 110)), BorderThickness = new Thickness(primary ? 0 : 1), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 8),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            b.Click += (_, _) => click(); return b;
        }
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,*"), ColumnSpacing = 6 };
        top.Children.Add(Pill("✓ " + Loc.T("ia.review.approve"), AiTheme.Indigo, true, () => Decide("APPROVED", "ia.review.approved", AiTheme.Green, false)));
        var edit = Pill("✎ " + Loc.T("ia.review.edit"), AiTheme.Violet, false, () => Decide("EDIT", "ia.review.edited", AiTheme.Amber, true)); Grid.SetColumn(edit, 1); top.Children.Add(edit);
        var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 6 };
        bottom.Children.Add(Pill("✕ " + Loc.T("ia.review.discard"), AiTheme.Red, false, () => Decide("DISCARDED", "ia.review.discarded", AiTheme.Red, false)));
        var regen = Pill("↻ " + Loc.T("ia.review.regenerate"), AiTheme.Blue, false, () => Decide("REGENERATE", "ia.review.regenerated", AiTheme.Blue, false)); Grid.SetColumn(regen, 1); bottom.Children.Add(regen);
        actions.Children.Add(top); actions.Children.Add(bottom);

        var foot = new StackPanel { Spacing = 6, Margin = new Thickness(14, 10, 14, 12), Children = { actions, status } };
        card.Child = new StackPanel { Children = { head, body, new Border { Background = AiTheme.Surface, Child = foot } } };
        return card;
    }

    private static Control DiffBox(string text, Color color, bool removed) => new Border
    {
        Background = AiTheme.Tint(color, 22), BorderBrush = new SolidColorBrush(color), BorderThickness = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(0, 8, 8, 0), Padding = new Thickness(10, 7),
        Child = new SelectableTextBlock { Text = text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, LineHeight = 18, Foreground = new SolidColorBrush(removed ? Color.Parse("#B91C1C") : Color.Parse("#065F46")), FontWeight = removed ? FontWeight.Normal : FontWeight.Medium, TextDecorations = removed ? TextDecorations.Strikethrough : null, Opacity = removed ? 0.85 : 1 },
    };
}
