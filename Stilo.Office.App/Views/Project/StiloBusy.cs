using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Stilo.Office.App.Views.Project;

/// <summary>
/// The Stilo throbber, a port of the web one (Components/Throbber.razor + .sd-write in app.css): the nib mark (read from the same
/// stilo-mark.svg) with the ink line that writes itself, 1.6 s ease-in-out, back and forth. Same sizes and colours as the web version.
/// </summary>
public sealed class StiloThrobber : Control
{
    private const double MarkW = 42, MarkH = 72, InkW = 140, Gap = 10, InkViewW = 120, InkViewH = 40, DashLen = 160, InkStroke = 2.2;
    private static Geometry? _mark;
    private static readonly Geometry Ink = Geometry.Parse("M4 30c14-18 22-22 30-8s14 10 22-4 16-12 24 2 14 10 34-6");
    private static readonly IBrush MarkBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 1, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse("#9C7434"), 0), new GradientStop(Color.Parse("#C9A24E"), .55), new GradientStop(Color.Parse("#E6C983"), 1) },
    };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly System.Diagnostics.Stopwatch _clock = new();

    public StiloThrobber() { Width = InkW; Height = MarkH + Gap + InkW * InkViewH / InkViewW; _timer.Tick += (_, _) => InvalidateVisual(); }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); _clock.Restart(); _timer.Start(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { _timer.Stop(); base.OnDetachedFromVisualTree(e); }

    private static Geometry? Mark()
    {
        if (_mark != null) return _mark;
        try
        {
            using var s = AssetLoader.Open(new Uri("avares://StiloOffice/Assets/stilo-mark.svg"));
            var svg = new StreamReader(s).ReadToEnd();
            var m = System.Text.RegularExpressions.Regex.Match(svg, "<path[^>]* d=\"([^\"]+)\"");
            return _mark = m.Success ? Geometry.Parse("F0 " + m.Groups[1].Value) : null;
        }
        catch { return null; }
    }

    public override void Render(DrawingContext dc)
    {
        if (Mark() is { } mark)
        {
            var k = MarkH / 100.0;                                    // the svg viewBox is 58.71 x 100
            using (dc.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation((Bounds.Width - MarkW) / 2, 0)))
                dc.DrawGeometry(MarkBrush, null, mark);
        }
        // CSS: animation sd-ink 1.6s ease-in-out infinite alternate; stroke-dashoffset 160 -> 0
        var period = 1.6; var x = _clock.Elapsed.TotalSeconds / period;
        var phase = x % 2; var t = phase <= 1 ? phase : 2 - phase;
        var ease = t * t * (3 - 2 * t);
        var scale = InkW / InkViewW;
        using (dc.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(0, MarkH + Gap)))
            dc.DrawGeometry(null, new Pen(PUi.Br("#C9A24E"), InkStroke, new DashStyle([DashLen / InkStroke, DashLen / InkStroke], DashLen * (1 - ease) / InkStroke), PenLineCap.Round), Ink);
    }
}

/// <summary>Busy veil over the whole application: every open window (main window and dialogs) gets the throbber and stops answering clicks. Use with <c>using</c> or <see cref="Run"/>.</summary>
public static class StiloBusy
{
    public static BusyHandle Show(Visual host, string? text = null)
    {
        var tops = new List<TopLevel>();
        if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime d) tops.AddRange(d.Windows);
        if (TopLevel.GetTopLevel(host) is { } own && !tops.Contains(own)) tops.Add(own);
        var parts = new List<(OverlayLayer Layer, Control Veil, TextBlock Label, IDisposable Size)>();
        foreach (var top in tops)
        {
            if (OverlayLayer.GetOverlayLayer(top) is not { } layer) continue;
            var label = new TextBlock { Text = text ?? "", FontSize = 14, FontStyle = FontStyle.Italic, FontFamily = new FontFamily("Georgia, serif"), Foreground = PUi.Br("#6B6256"), TextAlignment = TextAlignment.Center, MaxWidth = 420, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, IsVisible = !string.IsNullOrEmpty(text) };
            var box = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 10, Children = { new StiloThrobber(), label } };
            var veil = new Border { Background = PUi.Br("#FFFFFF", 0.82), Child = box, IsHitTestVisible = true, Focusable = true };
            veil.PointerPressed += (_, e) => e.Handled = true;
            // the overlay layer is a canvas: it does not stretch its children, so the veil follows the size of the window
            var size = top.GetObservable(Visual.BoundsProperty).Subscribe(new SizeFollower(veil));
            layer.Children.Add(veil);
            parts.Add((layer, veil, label, size));
        }
        return new BusyHandle(parts);
    }

    /// <summary>Runs the work with the veil on; work that is heavy on the CPU should itself use <c>Task.Run</c> so the ink keeps moving.</summary>
    public static async Task Run(Visual host, string? text, Func<Task> work)
    {
        using var _ = Show(host, text);
        await Task.Yield();
        await work();
    }

    public static async Task<T> Run<T>(Visual host, string? text, Func<Task<T>> work)
    {
        using var _ = Show(host, text);
        await Task.Yield();
        return await work();
    }
}

/// <summary>The veil on screen; dispose it to remove it. <see cref="Text"/> can change while it shows.</summary>
public sealed class BusyHandle(List<(OverlayLayer Layer, Control Veil, TextBlock Label, IDisposable Size)> parts) : IDisposable
{
    public string? Text { set { foreach (var p in parts) { p.Label.Text = value ?? ""; p.Label.IsVisible = !string.IsNullOrEmpty(value); } } }
    public void Dispose() { foreach (var p in parts) { p.Size.Dispose(); p.Layer.Children.Remove(p.Veil); } parts.Clear(); }
}

internal sealed class SizeFollower(Control veil) : IObserver<Rect>
{
    public void OnNext(Rect b) { veil.Width = b.Width; veil.Height = b.Height; }
    public void OnError(Exception error) { }
    public void OnCompleted() { }
}
