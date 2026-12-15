using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Stilo.Office.Images.Engine;
using static Stilo.Office.App.Views.Images.EditorUi;

namespace Stilo.Office.App.Views.Images;

/// <summary>Quadrato saturazione (x) / luminosità (y) per la tinta corrente.</summary>
internal sealed class SvSquare : Control
{
    public double Hue { get; set; }
    public double Saturation { get; set; }
    public double Value { get; set; } = 1;
    public event Action<double, double>? PickedSv;

    public SvSquare() { Height = 120; Cursor = new Cursor(StandardCursorType.Cross); }

    public override void Render(DrawingContext ctx)
    {
        var r = new Rect(Bounds.Size);
        var (hr, hg, hb) = ColorMath.HsvToRgb(Hue, 1, 1);
        var round = new RoundedRect(r, 8);
        using (ctx.PushClip(round))
        {
            ctx.DrawRectangle(new SolidColorBrush(Color.FromRgb(hr, hg, hb)), null, r);
            ctx.DrawRectangle(new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Colors.White, 0), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) },
            }, null, r);
            ctx.DrawRectangle(new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.FromArgb(0, 0, 0, 0), 0), new GradientStop(Colors.Black, 1) },
            }, null, r);
        }
        var p = new Point(Saturation * r.Width, (1 - Value) * r.Height);
        ctx.DrawEllipse(null, new Pen(Brushes.White, 2), p, 6, 6);
        ctx.DrawEllipse(null, new Pen(Brushes.Black, 1), p, 7.5, 7.5);
    }

    private void Pick(Point p)
    {
        Saturation = Math.Clamp(p.X / Bounds.Width, 0, 1);
        Value = 1 - Math.Clamp(p.Y / Bounds.Height, 0, 1);
        InvalidateVisual();
        PickedSv?.Invoke(Saturation, Value);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) { e.Pointer.Capture(this); Pick(e.GetPosition(this)); }
    protected override void OnPointerMoved(PointerEventArgs e) { if (e.Pointer.Captured == this) Pick(e.GetPosition(this)); }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) => e.Pointer.Capture(null);
}

/// <summary>Striscia della tinta (0..360).</summary>
internal sealed class HueStrip : Control
{
    public double Hue { get; set; }
    public event Action<double>? PickedHue;

    public HueStrip() { Height = 14; Cursor = new Cursor(StandardCursorType.Hand); }

    public override void Render(DrawingContext ctx)
    {
        var r = new Rect(Bounds.Size);
        var brush = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative) };
        for (var i = 0; i <= 6; i++)
        {
            var (rr, gg, bb) = ColorMath.HsvToRgb(i * 60, 1, 1);
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(rr, gg, bb), i / 6.0));
        }
        ctx.DrawRectangle(brush, null, r, 7, 7);
        var x = Hue / 360 * r.Width;
        ctx.DrawEllipse(null, new Pen(Brushes.White, 2), new Point(x, r.Height / 2), 6, 6);
        ctx.DrawEllipse(null, new Pen(Brushes.Black, 1), new Point(x, r.Height / 2), 7.5, 7.5);
    }

    private void Pick(Point p)
    {
        Hue = Math.Clamp(p.X / Bounds.Width, 0, 1) * 360;
        InvalidateVisual();
        PickedHue?.Invoke(Hue);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) { e.Pointer.Capture(this); Pick(e.GetPosition(this)); }
    protected override void OnPointerMoved(PointerEventArgs e) { if (e.Pointer.Captured == this) Pick(e.GetPosition(this)); }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) => e.Pointer.Capture(null);
}

/// <summary>Campioni di primo piano e sfondo (quadrati sovrapposti, come PhotoCraft Pro) con scambio e ripristino.</summary>
internal sealed class ColorChips : Control
{
    public (byte r, byte g, byte b) Foreground { get; set; }
    public (byte r, byte g, byte b) Background { get; set; }
    /// <summary>True = il pannello colore modifica lo sfondo.</summary>
    public bool EditBackground { get; set; }
    public event Action<bool>? TargetChanged;

    public ColorChips() { Width = 56; Height = 50; Cursor = new Cursor(StandardCursorType.Hand); }

    private static readonly Rect FgRect = new(0, 0, 30, 30);
    private static readonly Rect BgRect = new(20, 18, 30, 30);

    public override void Render(DrawingContext ctx)
    {
        void Chip(Rect rect, (byte r, byte g, byte b) c, bool selected)
        {
            ctx.DrawRectangle(new SolidColorBrush(Color.FromRgb(c.r, c.g, c.b)), new Pen(Br(selected ? Gold : Line), selected ? 2.2 : 1.2), rect, 7, 7);
        }
        Chip(BgRect, Background, EditBackground);
        Chip(FgRect, Foreground, !EditBackground);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var p = e.GetPosition(this);
        var wantBg = BgRect.Contains(p) && !FgRect.Contains(p);
        if (wantBg == EditBackground) return;
        EditBackground = wantBg;
        InvalidateVisual();
        TargetChanged?.Invoke(wantBg);
    }
}
