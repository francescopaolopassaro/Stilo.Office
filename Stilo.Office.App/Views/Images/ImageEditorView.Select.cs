using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;
using SelectionMode = Stilo.Office.Images.Engine.SelectionMode;

namespace Stilo.Office.App.Views.Images;

/// <summary>Forme possibili del selezionatore: tutte le forme del disegno più lazo libero e lazo a punti.</summary>
internal enum SelKind { Rectangle, Rounded, Ellipse, Triangle, Diamond, Pentagon, Hexagon, Star, Arrow, Line, Heart, RightTriangle, Trapezoid, ArrowLeft, ArrowUp, ArrowDown, Callout, Plus, Octagon, Lasso, Polygon }

// Strumento «Selezione»: selezione per forme, a mano libera e a punti (poligonale), con modalità Sostituisci/Aggiungi/Sottrai/Interseca.
public sealed partial class ImageEditorView
{
    private bool _selTool;
    private SelKind _selKind = SelKind.Rectangle;
    private Point? _selStart, _selNow, _hover;
    private readonly List<Point> _pts = new();
    private DateTime _lastClick = DateTime.MinValue;
    private bool _selReady;

    private static readonly string[] KindKeys =
    [
        "img.shape.rect", "img.shape.round", "img.shape.ellipse", "img.shape.triangle", "img.shape.diamond", "img.shape.pentagon",
        "img.shape.hexagon", "img.shape.star", "img.shape.arrow", "img.shape.line", "img.shape.heart", "img.shape.rtriangle", "img.shape.trapezoid", "img.shape.arrowl", "img.shape.arrowu", "img.shape.arrowd", "img.shape.callout", "img.shape.plus", "img.shape.octagon", "img.sel.lasso", "img.sel.polygon",
    ];

    // ── Opzioni e flyout ─────────────────────────────────────────────────────────

    private void InitSelect()
    {
        _selReady = true;
        foreach (var b in new[] { SelModeR, SelModeA, SelModeS, SelModeI })
            b.IsCheckedChanged += (_, _) =>
            {
                if (b.IsChecked != true) { if (new[] { SelModeR, SelModeA, SelModeS, SelModeI }.All(o => o.IsChecked != true)) b.IsChecked = true; return; }
                foreach (var o in new[] { SelModeR, SelModeA, SelModeS, SelModeI }.Where(o => o != b)) o.IsChecked = false;
                Canvas.BaseMode = BaseSelMode;
            };
        SelModeR.IsChecked = true;

        SelectBtn.Flyout = KindFlyout(Enumerable.Range(0, KindKeys.Length).Where(i => i != (int)SelKind.Line).Select(i => (SelKind)i), k => ActivateSelect(k));
        ShapeBtn.Flyout = KindFlyout(Enum.GetValues<ShapeKind>().Select(k => (SelKind)(int)k), k => ActivateShape((ShapeKind)(int)k));
    }

    private SelectionMode BaseSelMode =>
        SelModeA.IsChecked == true ? SelectionMode.Add : SelModeS.IsChecked == true ? SelectionMode.Subtract :
        SelModeI.IsChecked == true ? SelectionMode.Intersect : SelectionMode.Replace;

    private static Geometry? KindIcon(SelKind k) => k switch
    {
        SelKind.Lasso => Geometry.Parse("M5 14c-3-3 0-9 6-9s9 4 6 8-7 1-6 4-5 3-6-3z"),
        SelKind.Polygon => Geometry.Parse("M4 17 8 5l8 3 4 9-7 3z"),
        _ => ShapeKit.Build(new ShapeSpec((ShapeKind)(int)k, true, (0, 0, 0), false, (0, 0, 0), 1, BorderStyle.Solid, 5, 5, 1), new Rect(2, 3, 18, 15)),
    };

    /// <summary>Flyout con l'elenco di tutte le forme (icona + nome): si apre cliccando sul pulsante dello strumento.</summary>
    private MenuFlyout KindFlyout(IEnumerable<SelKind> kinds, Action<SelKind> pick)
    {
        var fly = new MenuFlyout { Placement = PlacementMode.RightEdgeAlignedTop };
        foreach (var k in kinds)
        {
            var kk = k;
            var mi = new MenuItem
            {
                Header = Loc.T(KindKeys[(int)k]),
                Icon = new Avalonia.Controls.Shapes.Path { Data = KindIcon(k), Width = 20, Height = 20, Stretch = Stretch.Uniform, Stroke = new SolidColorBrush(Color.Parse("#1F2430")), StrokeThickness = 1.4, StrokeJoin = PenLineJoin.Round, Fill = new SolidColorBrush(Color.Parse("#229C7434")) },
            };
            mi.Click += (_, _) => pick(kk);
            fly.Items.Add(mi);
        }
        return fly;
    }

    // ── Attivazione ──────────────────────────────────────────────────────────────

    private void ActivateSelect(SelKind? kind = null)
    {
        SelectTool(ToolKind.Picker);
        if (!_selReady) InitSelect();
        if (kind is { } k) _selKind = k;
        _selTool = true; _pts.Clear(); _selStart = _selNow = _hover = null;
        SelModes.IsVisible = true; SelFeatherOpt.IsVisible = true;
        RefreshOptionsBar();
        Canvas.BaseMode = BaseSelMode;
        SelectBtn.Classes.Set("active", true);
        foreach (var b in ToolButtons().Where(b => b != SelectBtn)) b.Classes.Set("active", false);
        Canvas.Cursor = new Cursor(StandardCursorType.Cross);
        Canvas.HoverMove = (x, y) => { if (_selKind == SelKind.Polygon && _pts.Count > 0) { _hover = new Point(x, y); Canvas.InvalidateVisual(); } };

        if (_selKind == SelKind.Polygon)
            Canvas.Intercept = (x, y) => PolygonClick(new Point(x, y));
        else
        {
            Canvas.DragDown = (x, y) =>
            {
                if (_selKind == SelKind.Lasso) { _pts.Clear(); _pts.Add(new Point(x, y)); }
                else _selStart = _selNow = new Point(x, y);
            };
            Canvas.DragMove = (x, y) =>
            {
                if (_selKind == SelKind.Lasso) { if (_pts.Count > 0 && Dist(_pts[^1], new Point(x, y)) > 0.8) _pts.Add(new Point(x, y)); }
                else if (_selStart is not null) _selNow = new Point(x, y);
                Canvas.InvalidateVisual();
            };
            Canvas.DragUp = (x, y) =>
            {
                if (_selKind == SelKind.Lasso) { CommitPolygon(HistoryLabelsSelect.Lasso); return; }
                if (_selStart is not { } s) return;
                var e = new Point(x, y); _selStart = _selNow = null; Canvas.InvalidateVisual();
                CommitSelShape(s, e);
            };
        }
        Canvas.Overlay = DrawSelOverlay;
    }

    private static double Dist(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    // ── Lazo a punti ─────────────────────────────────────────────────────────────

    private void PolygonClick(Point p)
    {
        var now = DateTime.UtcNow; var dbl = (now - _lastClick).TotalMilliseconds < 350; _lastClick = now;
        if (_pts.Count >= 3 && (dbl || Dist(_pts[0], p) * Canvas.Zoom < 9)) { CommitPolygon(HistoryLabelsSelect.Lasso); return; }
        if (dbl && _pts.Count > 0 && Dist(_pts[^1], p) < 2) return;
        _pts.Add(p); Canvas.InvalidateVisual();
    }

    /// <summary>Tasti del lazo a punti: Invio chiude, Esc annulla, Backspace toglie l'ultimo punto. Restituisce true se gestiti.</summary>
    private bool SelectKey(Key key)
    {
        if (!_selTool || _pts.Count == 0) return false;
        switch (key)
        {
            case Key.Enter: if (_pts.Count >= 3) CommitPolygon(HistoryLabelsSelect.Lasso); else { _pts.Clear(); Canvas.InvalidateVisual(); } return true;
            case Key.Escape: _pts.Clear(); _hover = null; Canvas.InvalidateVisual(); return true;
            case Key.Back: _pts.RemoveAt(_pts.Count - 1); Canvas.InvalidateVisual(); return true;
        }
        return false;
    }

    private void CommitPolygon(string label)
    {
        var pts = _pts.ToList(); _pts.Clear(); _hover = null; Canvas.InvalidateVisual();
        if (pts.Count < 3) return;
        if (SelectionKit.PolygonMask(pts, _doc.Width, _doc.Height) is { } m) ApplySelMask(m, label);
    }

    // ── Forme ────────────────────────────────────────────────────────────────────

    private void CommitSelShape(Point a, Point b)
    {
        var r = ShapeRect(a, b, _lastModifiers);
        if (r.Width < 1 || r.Height < 1) return;
        var kind = (ShapeKind)(int)_selKind;
        var spec = new ShapeSpec(kind, true, (255, 255, 255), false, (0, 0, 0), 1, BorderStyle.Solid, Math.Min(r.Width, r.Height) * 0.2, 5, 1);
        if (SelectionKit.ShapeMask(spec, r, _doc.Width, _doc.Height) is { } m) ApplySelMask(m, HistoryLabelsSelect.Shape);
    }

    private void ApplySelMask(byte[] mask, string label)
    {
        var f = (int)SelFeatherOpt.Value;
        if (f > 0) SelectionKit.Feather(mask, _doc.Width, _doc.Height, f);
        var mode = _lastModifiers.HasFlag(KeyModifiers.Shift) && _lastModifiers.HasFlag(KeyModifiers.Alt) ? SelectionMode.Intersect
            : _lastModifiers.HasFlag(KeyModifiers.Shift) ? SelectionMode.Add : _lastModifiers.HasFlag(KeyModifiers.Alt) ? SelectionMode.Subtract : BaseSelMode;
        _doc.SelectMask(mask, mode, label);
    }

    private static readonly IPen DashBlack = new Pen(Brushes.Black, 1.3);
    private static readonly IPen DashWhite = new Pen(Brushes.White, 1.3, new DashStyle([4, 4], 0));

    private void DrawSelOverlay(DrawingContext ctx, Func<Point, Point> toScreen)
    {
        if (_selKind is SelKind.Lasso or SelKind.Polygon)
        {
            if (_pts.Count == 0) return;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(toScreen(_pts[0]), false);
                for (var i = 1; i < _pts.Count; i++) c.LineTo(toScreen(_pts[i]));
                if (_selKind == SelKind.Polygon && _hover is { } h) c.LineTo(toScreen(h));
                c.EndFigure(false);
            }
            ctx.DrawGeometry(null, DashBlack, g); ctx.DrawGeometry(null, DashWhite, g);
            if (_selKind == SelKind.Polygon)
                foreach (var (p, i) in _pts.Select((p, i) => (toScreen(p), i)))
                    ctx.DrawRectangle(i == 0 ? Brushes.Gold : Brushes.White, DashBlack, new Rect(p.X - 3.5, p.Y - 3.5, 7, 7));
            return;
        }
        if (_selStart is not { } a || _selNow is not { } b) return;
        var rect = ShapeRect(a, b, _lastModifiers);
        var spec = new ShapeSpec((ShapeKind)(int)_selKind, false, (0, 0, 0), false, (0, 0, 0), 1, BorderStyle.Solid, Math.Min(rect.Width, rect.Height) * 0.2 * Canvas.Zoom, 5, 1);
        var geo = ShapeKit.Build(spec, new Rect(toScreen(rect.TopLeft), toScreen(rect.BottomRight)));
        ctx.DrawGeometry(null, DashBlack, geo); ctx.DrawGeometry(null, DashWhite, geo);
    }
}

/// <summary>Converte forme e poligoni in maschere di selezione (0..255, bordo antialias) con Avalonia.</summary>
internal static class SelectionKit
{
    public static byte[]? ShapeMask(ShapeSpec spec, Rect r, int w, int h)
    {
        if (ShapeKit.Render(spec, r) is not { } img) return null;
        var mask = new byte[w * h];
        for (var y = 0; y < img.h; y++)
        {
            var dy = img.y + y; if ((uint)dy >= (uint)h) continue;
            for (var x = 0; x < img.w; x++)
            {
                var dx = img.x + x; if ((uint)dx >= (uint)w) continue;
                mask[dy * w + dx] = img.rgba[(y * img.w + x) * 4 + 3];
            }
        }
        return mask;
    }

    public static byte[]? PolygonMask(IReadOnlyList<Point> pts, int w, int h)
    {
        double minX = pts.Min(p => p.X), minY = pts.Min(p => p.Y), maxX = pts.Max(p => p.X), maxY = pts.Max(p => p.Y);
        int x0 = Math.Max(0, (int)Math.Floor(minX) - 1), y0 = Math.Max(0, (int)Math.Floor(minY) - 1);
        int x1 = Math.Min(w, (int)Math.Ceiling(maxX) + 1), y1 = Math.Min(h, (int)Math.Ceiling(maxY) + 1);
        int bw = x1 - x0, bh = y1 - y0; if (bw < 1 || bh < 1) return null;
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(pts[0].X - x0, pts[0].Y - y0), true);
            for (var i = 1; i < pts.Count; i++) c.LineTo(new Point(pts[i].X - x0, pts[i].Y - y0));
            c.EndFigure(true);
        }
        using var rtb = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(bw, bh), new Vector(96, 96));
        using (var ctx = rtb.CreateDrawingContext()) ctx.DrawGeometry(Brushes.White, null, g);
        var buf = new byte[bw * bh * 4];
        var hnd = System.Runtime.InteropServices.GCHandle.Alloc(buf, System.Runtime.InteropServices.GCHandleType.Pinned);
        try { rtb.CopyPixels(new PixelRect(0, 0, bw, bh), hnd.AddrOfPinnedObject(), buf.Length, bw * 4); }
        finally { hnd.Free(); }
        var mask = new byte[w * h];
        for (var y = 0; y < bh; y++)
            for (var x = 0; x < bw; x++) mask[(y0 + y) * w + x0 + x] = buf[(y * bw + x) * 4 + 3];
        return mask;
    }

    /// <summary>Sfuma il bordo della maschera (due passate di sfocatura a scatola).</summary>
    public static void Feather(byte[] m, int w, int h, int r)
    {
        var tmp = new float[m.Length]; var a = new float[m.Length];
        for (var i = 0; i < m.Length; i++) a[i] = m[i];
        for (var pass = 0; pass < 2; pass++)
        {
            for (var y = 0; y < h; y++)
            {
                double s = 0; for (var k = -r; k <= r; k++) s += a[y * w + Math.Clamp(k, 0, w - 1)];
                for (var x = 0; x < w; x++) { tmp[y * w + x] = (float)(s / (2 * r + 1)); s += a[y * w + Math.Clamp(x + r + 1, 0, w - 1)] - a[y * w + Math.Clamp(x - r, 0, w - 1)]; }
            }
            for (var x = 0; x < w; x++)
            {
                double s = 0; for (var k = -r; k <= r; k++) s += tmp[Math.Clamp(k, 0, h - 1) * w + x];
                for (var y = 0; y < h; y++) { a[y * w + x] = (float)(s / (2 * r + 1)); s += tmp[Math.Clamp(y + r + 1, 0, h - 1) * w + x] - tmp[Math.Clamp(y - r, 0, h - 1) * w + x]; }
            }
        }
        for (var i = 0; i < m.Length; i++) m[i] = (byte)Math.Clamp(Math.Round(a[i]), 0, 255);
    }
}
