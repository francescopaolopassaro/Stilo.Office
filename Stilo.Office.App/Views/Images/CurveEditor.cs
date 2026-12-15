using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Editor di curve tonali: clic aggiunge un punto, trascinamento lo sposta, doppio clic (o clic destro) lo rimuove.</summary>
public sealed class CurveEditor : Control
{
    private const double Pad = 10;
    public List<(double x, double y)>[] Curves { get; } = [Engine(), Engine(), Engine(), Engine()];
    public int Channel { get; set; }
    public int[]? Histogram { get; set; }
    public event Action? Changed;
    private int _drag = -1;

    private static List<(double x, double y)> Engine() => [(0, 0), (255, 255)];
    private List<(double x, double y)> Pts => Curves[Channel];

    public CurveEditor() { Width = 300; Height = 300; Cursor = new Cursor(StandardCursorType.Cross); ClipToBounds = false; }

    private double Side => Math.Min(Bounds.Width, Bounds.Height) - Pad * 2;
    private Point ToScreen((double x, double y) p) => new(Pad + p.x / 255 * Side, Pad + (1 - p.y / 255) * Side);
    private (double x, double y) ToValue(Point s) => (Math.Clamp((s.X - Pad) / Side * 255, 0, 255), Math.Clamp((1 - (s.Y - Pad) / Side) * 255, 0, 255));

    public void ResetChannel() { Curves[Channel] = Engine(); InvalidateVisual(); Changed?.Invoke(); }
    public void ResetAll() { for (var i = 0; i < 4; i++) Curves[i] = Engine(); InvalidateVisual(); Changed?.Invoke(); }
    public void SetPreset(Func<double, double> f)
    {
        Curves[Channel] = Enumerable.Range(0, 9).Select(i => { var x = i * 255.0 / 8; return (x, Math.Clamp(f(x / 255) * 255, 0, 255)); }).ToList();
        InvalidateVisual(); Changed?.Invoke();
    }

    private int Hit(Point s) { for (var i = 0; i < Pts.Count; i++) { var q = ToScreen(Pts[i]); if (Math.Abs(q.X - s.X) <= 8 && Math.Abs(q.Y - s.Y) <= 8) return i; } return -1; }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var s = e.GetPosition(this); var i = Hit(s);
        var right = e.GetCurrentPoint(this).Properties.IsRightButtonPressed;
        if (i >= 0 && (right || e.ClickCount >= 2) && i > 0 && i < Pts.Count - 1) { Pts.RemoveAt(i); InvalidateVisual(); Changed?.Invoke(); return; }
        if (i < 0 && !right)
        {
            var v = ToValue(s); Pts.Add(v); Pts.Sort((a, b) => a.x.CompareTo(b.x)); i = Pts.FindIndex(p => p == v);
            Changed?.Invoke();
        }
        _drag = i; e.Pointer.Capture(this); InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_drag < 0 || _drag >= Pts.Count) return;
        var v = ToValue(e.GetPosition(this));
        double lo = _drag == 0 ? 0 : Pts[_drag - 1].x + 1, hi = _drag == Pts.Count - 1 ? 255 : Pts[_drag + 1].x - 1;
        var x = _drag == 0 ? 0 : _drag == Pts.Count - 1 ? 255 : Math.Clamp(v.x, lo, hi);
        Pts[_drag] = (x, v.y); InvalidateVisual(); Changed?.Invoke();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); _drag = -1; e.Pointer.Capture(null); }

    private static readonly IBrush Bg = new SolidColorBrush(Color.Parse("#FFFEFB"));
    private static readonly IPen Grid = new Pen(new SolidColorBrush(Color.Parse("#E7DFCB")), 1);
    private static readonly IPen Diag = new Pen(new SolidColorBrush(Color.Parse("#CBBF9F")), 1, new DashStyle([3, 3], 0));
    private static readonly IPen Frame = new Pen(new SolidColorBrush(Color.Parse("#D8CDB0")), 1);

    public override void Render(DrawingContext ctx)
    {
        var side = Side; var box = new Rect(Pad, Pad, side, side);
        ctx.DrawRectangle(Bg, Frame, box, 6, 6);
        if (Histogram is { } h && h.Max() > 0)
        {
            var max = (double)h.Max(); var hb = new SolidColorBrush(Color.Parse("#26C9A24E"));
            for (var i = 0; i < 256; i++) { var bh = Math.Sqrt(h[i] / max) * side; ctx.DrawRectangle(hb, null, new Rect(Pad + i / 255.0 * side - 0.5, Pad + side - bh, Math.Max(1, side / 256), bh)); }
        }
        for (var i = 1; i < 4; i++) { var o = Pad + side * i / 4; ctx.DrawLine(Grid, new Point(o, Pad), new Point(o, Pad + side)); ctx.DrawLine(Grid, new Point(Pad, o), new Point(Pad + side, o)); }
        ctx.DrawLine(Diag, new Point(Pad, Pad + side), new Point(Pad + side, Pad));
        var color = Channel switch { 1 => "#C0392B", 2 => "#2E8B57", 3 => "#2F6FB5", _ => "#1F2430" };
        var lut = Stilo.Office.Images.Engine.Curves.BuildLut(Pts);
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(ToScreen((0, lut[0])), false);
            for (var i = 1; i < 256; i++) c.LineTo(ToScreen((i, lut[i])));
            c.EndFigure(false);
        }
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse(color)), 2, lineCap: PenLineCap.Round), g);
        for (var i = 0; i < Pts.Count; i++)
        {
            var q = ToScreen(Pts[i]);
            ctx.DrawEllipse(i == _drag ? new SolidColorBrush(Color.Parse("#9C7434")) : Brushes.White, new Pen(new SolidColorBrush(Color.Parse(color)), 2), q, 5, 5);
        }
    }
}
