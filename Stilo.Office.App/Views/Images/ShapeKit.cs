using Avalonia;
using Avalonia.Media;

namespace Stilo.Office.App.Views.Images;

public enum ShapeKind { Rectangle, Rounded, Ellipse, Triangle, Diamond, Pentagon, Hexagon, Star, Arrow, Line, Heart, RightTriangle, Trapezoid, ArrowLeft, ArrowUp, ArrowDown, Callout, Plus, Octagon }
public enum BorderStyle { Solid, Dash, Dot, DashDot }

/// <summary>Parametri di una forma vettoriale da rasterizzare su un nuovo livello.</summary>
public sealed record ShapeSpec(ShapeKind Kind, bool Fill, (byte r, byte g, byte b) FillColor, bool Border, (byte r, byte g, byte b) BorderColor,
    double Width, BorderStyle Style, double Corner, int Points, double Opacity);

/// <summary>Costruisce la geometria e la rasterizza (RGBA straight) con Avalonia; il motore immagini resta senza UI.</summary>
internal static class ShapeKit
{
    public static Geometry Build(ShapeSpec s, Rect r)
    {
        double cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, rx = r.Width / 2, ry = r.Height / 2;
        StreamGeometry Poly(IEnumerable<Point> pts, bool close = true)
        {
            var g = new StreamGeometry();
            using var c = g.Open();
            var first = true;
            foreach (var p in pts) { if (first) { c.BeginFigure(p, true); first = false; } else c.LineTo(p); }
            c.EndFigure(close);
            return g;
        }
        IEnumerable<Point> Regular(int n, double rot = -Math.PI / 2) =>
            Enumerable.Range(0, n).Select(i => new Point(cx + rx * Math.Cos(rot + 2 * Math.PI * i / n), cy + ry * Math.Sin(rot + 2 * Math.PI * i / n)));

        switch (s.Kind)
        {
            case ShapeKind.Rectangle: return new RectangleGeometry(r);
            case ShapeKind.Rounded:
                var k = Math.Min(s.Corner, Math.Min(r.Width, r.Height) / 2);
                return new RectangleGeometry(r, k, k);
            case ShapeKind.Ellipse: return new EllipseGeometry(r);
            case ShapeKind.Triangle: return Poly([new(cx, r.Top), new(r.Right, r.Bottom), new(r.Left, r.Bottom)]);
            case ShapeKind.Diamond: return Poly([new(cx, r.Top), new(r.Right, cy), new(cx, r.Bottom), new(r.Left, cy)]);
            case ShapeKind.Pentagon: return Poly(Regular(5));
            case ShapeKind.Hexagon: return Poly(Regular(6, 0));
            case ShapeKind.Star:
                var n = Math.Clamp(s.Points, 3, 16);
                return Poly(Enumerable.Range(0, n * 2).Select(i =>
                {
                    var a = -Math.PI / 2 + Math.PI * i / n;
                    var f = i % 2 == 0 ? 1 : 0.42;
                    return new Point(cx + rx * f * Math.Cos(a), cy + ry * f * Math.Sin(a));
                }));
            case ShapeKind.Arrow:
                {
                    var neck = r.Width * 0.6; var h = r.Height;
                    return Poly([new(r.Left, r.Top + h * 0.3), new(r.Left + neck, r.Top + h * 0.3), new(r.Left + neck, r.Top), new(r.Right, cy),
                        new(r.Left + neck, r.Bottom), new(r.Left + neck, r.Top + h * 0.7), new(r.Left, r.Top + h * 0.7)]);
                }
            case ShapeKind.RightTriangle: return Poly([new(r.Left, r.Top), new(r.Right, r.Bottom), new(r.Left, r.Bottom)]);
            case ShapeKind.Trapezoid: return Poly([new(r.Left + r.Width * 0.2, r.Top), new(r.Right - r.Width * 0.2, r.Top), new(r.Right, r.Bottom), new(r.Left, r.Bottom)]);
            case ShapeKind.Octagon: return Poly(Regular(8, -Math.PI / 2 + Math.PI / 8));
            case ShapeKind.Plus:
                {
                    double a = r.Width * 0.33, b = r.Height * 0.33;
                    return Poly([new(r.Left + a, r.Top), new(r.Right - a, r.Top), new(r.Right - a, r.Top + b), new(r.Right, r.Top + b), new(r.Right, r.Bottom - b), new(r.Right - a, r.Bottom - b), new(r.Right - a, r.Bottom), new(r.Left + a, r.Bottom), new(r.Left + a, r.Bottom - b), new(r.Left, r.Bottom - b), new(r.Left, r.Top + b), new(r.Left + a, r.Top + b)]);
                }
            case ShapeKind.Callout:
                {
                    double w = r.Width, h = r.Height, by = r.Bottom - h * 0.22;
                    return Poly([new(r.Left, r.Top), new(r.Right, r.Top), new(r.Right, by), new(r.Left + w * 0.5, by), new(r.Left + w * 0.22, r.Bottom), new(r.Left + w * 0.28, by), new(r.Left, by)]);
                }
            case ShapeKind.ArrowLeft or ShapeKind.ArrowUp or ShapeKind.ArrowDown:
                {
                    // freccia verso destra in un riquadro unitario, poi ruotata/specchiata
                    Point[] unit = [new(0, 0.3), new(0.6, 0.3), new(0.6, 0), new(1, 0.5), new(0.6, 1), new(0.6, 0.7), new(0, 0.7)];
                    Point Map(Point u) => s.Kind switch
                    {
                        ShapeKind.ArrowLeft => new(r.Left + r.Width * (1 - u.X), r.Top + r.Height * u.Y),
                        ShapeKind.ArrowUp => new(r.Left + r.Width * u.Y, r.Top + r.Height * (1 - u.X)),
                        _ => new(r.Left + r.Width * u.Y, r.Top + r.Height * u.X),
                    };
                    return Poly(unit.Select(Map));
                }
            case ShapeKind.Line: { var g = new StreamGeometry(); using var c = g.Open(); c.BeginFigure(r.TopLeft, false); c.LineTo(r.BottomRight); c.EndFigure(false); return g; }
            default: // cuore (Heart)
                {
                    var g = new StreamGeometry();
                    using var c = g.Open();
                    double w = r.Width, h = r.Height, x = r.X, y = r.Y;
                    c.BeginFigure(new Point(x + w / 2, y + h), true);
                    c.CubicBezierTo(new Point(x - w * 0.1, y + h * 0.62), new Point(x + w * 0.05, y - h * 0.05), new Point(x + w / 2, y + h * 0.28));
                    c.CubicBezierTo(new Point(x + w * 0.95, y - h * 0.05), new Point(x + w * 1.1, y + h * 0.62), new Point(x + w / 2, y + h));
                    c.EndFigure(true);
                    return g;
                }
        }
    }

    public static Pen? MakePen(ShapeSpec s, double scale = 1)
    {
        if (!s.Border || s.Width <= 0) return null;
        var w = s.Width * scale;
        DashStyle? dash = s.Style switch
        {
            BorderStyle.Dash => new DashStyle([4, 2.5], 0),
            BorderStyle.Dot => new DashStyle([0.1, 2], 0),
            BorderStyle.DashDot => new DashStyle([4, 2, 0.1, 2], 0),
            _ => null,
        };
        return new Pen(new SolidColorBrush(Color.FromRgb(s.BorderColor.r, s.BorderColor.g, s.BorderColor.b)), w, dash,
            s.Style == BorderStyle.Dot ? PenLineCap.Round : PenLineCap.Flat, PenLineJoin.Round);
    }

    public static IBrush? MakeFill(ShapeSpec s) =>
        s.Fill && s.Kind != ShapeKind.Line ? new SolidColorBrush(Color.FromRgb(s.FillColor.r, s.FillColor.g, s.FillColor.b)) : null;

    /// <summary>Rasterizza la forma nel rettangolo (coordinate immagine). Restituisce pixel e posizione del bordo in alto a sinistra.</summary>
    public static (int x, int y, int w, int h, byte[] rgba)? Render(ShapeSpec s, Rect r)
    {
        var pen = MakePen(s);
        // Una linea senza bordo sarebbe invisibile: usa comunque uno spessore.
        if (s.Kind == ShapeKind.Line && pen is null) pen = MakePen(s with { Border = true, Width = Math.Max(1, s.Width) });
        var pad = Math.Ceiling((pen?.Thickness ?? 0) / 2) + 2;
        int x = (int)Math.Floor(r.X - pad), y = (int)Math.Floor(r.Y - pad);
        int w = (int)Math.Ceiling(r.Width + pad * 2) + 1, h = (int)Math.Ceiling(r.Height + pad * 2) + 1;
        if (w < 1 || h < 1 || (long)w * h > 60_000_000) return null;
        var local = new Rect(r.X - x, r.Y - y, r.Width, r.Height);
        using var rtb = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
        using (var ctx = rtb.CreateDrawingContext())
            using (ctx.PushOpacity(Math.Clamp(s.Opacity, 0, 1)))
                ctx.DrawGeometry(MakeFill(s), pen, Build(s, local));
        var buf = new byte[w * h * 4];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(buf, System.Runtime.InteropServices.GCHandleType.Pinned);
        try { rtb.CopyPixels(new PixelRect(0, 0, w, h), handle.AddrOfPinnedObject(), buf.Length, w * 4); }
        finally { handle.Free(); }
        for (var i = 0; i < buf.Length; i += 4)
        {
            byte b = buf[i], g = buf[i + 1], rr = buf[i + 2], a = buf[i + 3];
            if (a == 0) { buf[i] = buf[i + 1] = buf[i + 2] = 0; continue; }
            buf[i] = (byte)Math.Min(255, rr * 255 / a); buf[i + 1] = (byte)Math.Min(255, g * 255 / a); buf[i + 2] = (byte)Math.Min(255, b * 255 / a);
        }
        return (x, y, w, h, buf);
    }
}
