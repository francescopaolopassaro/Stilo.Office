using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Stilo.Office.App.Views.Ai;

/// <summary>
/// Aspetto della dock «Intelligenza Artificiale»: moderno e colorato come un assistente di chat, VOLUTAMENTE diverso dall'oro di Stilo
/// (indaco, viola e rosa con superfici chiare). Tutto in un punto, così cambiare tavolozza non richiede di toccare i controlli.
/// </summary>
internal static class AiTheme
{
    public static readonly Color Indigo = Color.Parse("#6366F1");
    public static readonly Color Violet = Color.Parse("#8B5CF6");
    public static readonly Color Pink = Color.Parse("#EC4899");
    public static readonly Color Green = Color.Parse("#10B981");
    public static readonly Color Amber = Color.Parse("#F59E0B");
    public static readonly Color Blue = Color.Parse("#3B82F6");
    public static readonly Color Red = Color.Parse("#EF4444");
    public static readonly Color Teal = Color.Parse("#14B8A6");
    public static readonly Color Orange = Color.Parse("#F97316");

    public static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#1F2330"));
    public static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#6B7280"));
    public static readonly IBrush Surface = new SolidColorBrush(Color.Parse("#F6F7FB"));
    public static readonly IBrush Line = new SolidColorBrush(Color.Parse("#E6E8F0"));
    public static readonly IBrush Page = Brushes.White;
    public static readonly IBrush IndigoBrush = new SolidColorBrush(Indigo);
    public static readonly IBrush RedBrush = new SolidColorBrush(Red);
    public static readonly IBrush GreenBrush = new SolidColorBrush(Green);

    /// <summary>Il gradiente della firma dell'assistente: indaco, viola, rosa.</summary>
    public static LinearGradientBrush Signature() => Gradient(Indigo, Violet, Pink);

    /// <summary>Gradiente indaco-viola, per le bolle dell'utente e i pulsanti.</summary>
    public static LinearGradientBrush Primary() => Gradient(Indigo, Violet);

    public static LinearGradientBrush Gradient(params Color[] colors)
    {
        var brush = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative) };
        for (var i = 0; i < colors.Length; i++) brush.GradientStops.Add(new GradientStop(colors[i], colors.Length == 1 ? 0 : i / (double)(colors.Length - 1)));
        return brush;
    }

    public static IBrush Solid(Color c) => new SolidColorBrush(c);
    public static IBrush Tint(Color c, byte alpha = 28) => new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));

    public static BoxShadows Shadow(byte alpha = 22, double blur = 10, double y = 2)
        => new(new BoxShadow { OffsetX = 0, OffsetY = y, Blur = blur, Color = Color.FromArgb(alpha, 20, 24, 60) });

    /// <summary>L'«avatar» dell'assistente: un cerchio bianco con l'icona ufficiale di Kodinn.</summary>
    public static Control Avatar(double size)
        => new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = Brushes.White, BorderBrush = Line, BorderThickness = new Thickness(1),
            BoxShadow = Shadow(26, 10, 2),
            Child = new KodinnMark(size * 0.68) { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center },
        };

    /// <summary>La freccia «invia», disegnata (non un carattere di testo, che risulterebbe spostato nel cerchio).</summary>
    public static Control SendArrow(double size = 16) => new Avalonia.Controls.Shapes.Path
    {
        Width = size, Height = size, Stretch = Stretch.Uniform, Stroke = Brushes.White, StrokeThickness = 2.4, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round,
        Data = Geometry.Parse("M12 19V5 M5 12l7-7 7 7"), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
    };

    /// <summary>Il quadratino «ferma», disegnato.</summary>
    public static Control StopSquare(double size = 12) => new Border { Width = size, Height = size, CornerRadius = new CornerRadius(2), Background = Brushes.White, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };

    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace");
}

/// <summary>Tre puntini che pulsano a onda: «sta pensando». Anima solo mentre è visibile.</summary>
internal sealed class DotsThrobber : Control
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(70) };
    private double _phase;
    public IBrush Brush { get; set; } = AiTheme.IndigoBrush;

    public DotsThrobber()
    {
        Width = 30; Height = 12;
        _timer.Tick += (_, _) => { _phase += 0.55; InvalidateVisual(); };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); _timer.Start(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { _timer.Stop(); base.OnDetachedFromVisualTree(e); }

    public override void Render(DrawingContext context)
    {
        for (var i = 0; i < 3; i++)
        {
            var wave = 0.5 + 0.5 * Math.Sin(_phase - i * 0.9);
            var radius = 2.4 + 1.6 * wave;
            using (context.PushOpacity(0.3 + 0.7 * wave))
                context.DrawEllipse(Brush, null, new Point(5 + i * 10, 6), radius, radius);
        }
    }
}

/// <summary>Un anello che gira: «sto lavorando a questo passaggio».</summary>
internal sealed class ArcSpinner : Control
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private double _angle;
    public IBrush Brush { get; set; } = AiTheme.IndigoBrush;

    public ArcSpinner(double size = 16)
    {
        Width = size; Height = size;
        _timer.Tick += (_, _) => { _angle = (_angle + 20) % 360; InvalidateVisual(); };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); _timer.Start(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { _timer.Stop(); base.OnDetachedFromVisualTree(e); }

    public override void Render(DrawingContext context)
    {
        var c = new Point(Width / 2, Height / 2);
        var r = Math.Min(Width, Height) / 2 - 2;
        context.DrawEllipse(null, new Pen(AiTheme.Tint(AiTheme.Indigo, 40), 2.2), c, r, r);

        double a0 = _angle * Math.PI / 180, a1 = (_angle + 100) * Math.PI / 180;
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(c.X + r * Math.Cos(a0), c.Y + r * Math.Sin(a0)), false);
            g.ArcTo(new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1)), new Size(r, r), 0, false, SweepDirection.Clockwise);
            g.EndFigure(false);
        }
        context.DrawGeometry(null, new Pen(Brush, 2.2, lineCap: PenLineCap.Round), geo);
    }
}
