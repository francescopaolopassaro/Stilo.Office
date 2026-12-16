using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Strumenti Sfumatura (anteprima dal vivo mentre si trascina) e Ritaglio in prospettiva (quattro maniglie, griglia dei terzi, anteprima raddrizzata).</summary>
public sealed partial class ImageEditorView
{
    // ── Elementi grafici condivisi ───────────────────────────────────────────────

    private static IBrush CheckerBrush()
    {
        var dg = new DrawingGroup();
        dg.Children.Add(new GeometryDrawing { Brush = Brushes.White, Geometry = Geometry.Parse("M0,0 H8 V8 H0Z") });
        dg.Children.Add(new GeometryDrawing { Brush = new SolidColorBrush(Color.Parse("#DADADA")), Geometry = Geometry.Parse("M0,0 H4 V4 H0Z M4,4 H8 V8 H4Z") });
        return new DrawingBrush(dg) { TileMode = TileMode.Tile, DestinationRect = new RelativeRect(0, 0, 8, 8, RelativeUnit.Absolute), Stretch = Stretch.None };
    }

    private static LinearGradientBrush LinearBrush(GradientSpec g, RelativePoint a, RelativePoint b)
    {
        var br = new LinearGradientBrush { StartPoint = a, EndPoint = b };
        foreach (var s in g.Normalized().Stops) br.GradientStops.Add(new Avalonia.Media.GradientStop(Color.FromArgb(s.A, s.R, s.G, s.B), s.Pos));
        return br;
    }

    /// <summary>Campione della sfumatura (a sinistra→destra) su scacchiera, con angoli arrotondati.</summary>
    private static Border GradSwatch(GradientSpec g, double w, double h, double radius = 6)
    {
        var top = new Border { Background = LinearBrush(g, new RelativePoint(0, 0.5, RelativeUnit.Relative), new RelativePoint(1, 0.5, RelativeUnit.Relative)) };
        return new Border { Width = w, Height = h, CornerRadius = new CornerRadius(radius), ClipToBounds = true, BorderBrush = new SolidColorBrush(Color.Parse("#33000000")), BorderThickness = new Thickness(1), Background = CheckerBrush(), Child = top };
    }

    /// <summary>Miniatura dello stile (lineare, radiale…) disegnata con i colori correnti.</summary>
    private static WriteableBitmap StyleThumb(GradientSpec src, GradientStyle st, int w = 44, int h = 28)
    {
        var g = src.Clone(); g.Style = st; g = g.Normalized(); var buf = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var c = g.At(g.Param(x + 0.5, y + 0.5, w, h)); var bg = ((x / 4 + y / 4) & 1) == 0 ? 255 : 218; var a = c.a / 255.0; var o = (y * w + x) * 4;
                buf[o] = (byte)(c.b * a + bg * (1 - a)); buf[o + 1] = (byte)(c.g * a + bg * (1 - a)); buf[o + 2] = (byte)(c.r * a + bg * (1 - a)); buf[o + 3] = 255;
            }
        var bmp = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
        using (var fb = bmp.Lock()) System.Runtime.InteropServices.Marshal.Copy(buf, 0, fb.Address, buf.Length);
        return bmp;
    }

    private static readonly IBrush HandleFill = Brushes.White;
    private static readonly IPen HandleRing = new Pen(new SolidColorBrush(Color.Parse("#9C7434")), 2.2);
    private static readonly IPen HaloPen = new Pen(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), 4.5, lineCap: PenLineCap.Round);
    private static readonly IPen WhitePen = new Pen(Brushes.White, 2, lineCap: PenLineCap.Round);

    private static void DrawHandle(DrawingContext ctx, Point p, double r, bool active)
    {
        ctx.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), null, new Point(p.X, p.Y + 1.5), r + 2, r + 2);
        ctx.DrawEllipse(HandleFill, HandleRing, p, active ? r + 1.5 : r, active ? r + 1.5 : r);
        if (active) ctx.DrawEllipse(HandleRing.Brush, null, p, 2.5, 2.5);
    }

    // ══ Sfumatura ════════════════════════════════════════════════════════════════
    private bool _gradActive, _gradApplied;
    private GradientSpec _gradSpec = new();
    private bool _gradInit;
    private Border? _gradBar; private ComboBox? _gradStyle; private ContentControl? _gradPreview; private bool _gradBusy;
    private Point? _gradA, _gradB;

    private (byte r, byte g, byte b) Fg => _tools.Color;

    private static readonly (string id, Func<(byte r, byte g, byte b), (byte r, byte g, byte b), GradStop[]> make)[] GradPresets =
    [
        ("fgbg", (f, b) => [new(0, f.r, f.g, f.b, 255), new(1, b.r, b.g, b.b, 255)]),
        ("fgtr", (f, b) => [new(0, f.r, f.g, f.b, 255), new(1, f.r, f.g, f.b, 0)]),
        ("bw", (f, b) => [new(0, 0, 0, 0, 255), new(1, 255, 255, 255, 255)]),
        ("sunset", (f, b) => [new(0, 255, 94, 98, 255), new(0.5, 255, 153, 102, 255), new(1, 255, 204, 112, 255)]),
        ("rainbow", (f, b) => [new(0, 255, 0, 0, 255), new(0.2, 255, 210, 0, 255), new(0.4, 0, 200, 70, 255), new(0.6, 0, 190, 255, 255), new(0.8, 70, 60, 230, 255), new(1, 200, 0, 190, 255)]),
        ("chrome", (f, b) => [new(0, 245, 247, 250, 255), new(0.45, 120, 128, 140, 255), new(0.5, 40, 44, 52, 255), new(0.55, 150, 158, 170, 255), new(1, 235, 238, 243, 255)]),
        ("gold", (f, b) => [new(0, 138, 98, 28, 255), new(0.35, 240, 206, 110, 255), new(0.6, 190, 140, 50, 255), new(1, 250, 226, 150, 255)]),
        ("ocean", (f, b) => [new(0, 8, 60, 120, 255), new(0.55, 20, 150, 200, 255), new(1, 170, 235, 245, 255)]),
    ];

    private void ActivateGradient()
    {
        SelectTool(ToolKind.Picker);
        _gradActive = true;
        if (!_gradInit) { _gradInit = true; _gradSpec = new GradientSpec { Stops = [.. GradPresets[0].make(Fg, _tools.BackgroundColor)] }; }
        if (_gradBar is not null) { OptionsPanel.Children.Remove(_gradBar); _gradBar = null; }   // si ricostruisce: i campioni usano i colori correnti
        EnsureGradBar(); _gradBar!.IsVisible = true; RefreshGradBar(); RefreshOptionsBar();
        foreach (var b in ToolButtons()) b.Classes.Set("active", b.Tag as string == "Gradient");
        Canvas.Cursor = new Cursor(StandardCursorType.Cross);
        Canvas.DragDown = GradDown; Canvas.DragMove = GradMove; Canvas.DragUp = GradUp; Canvas.Overlay = GradOverlay; Canvas.InvalidateVisual();
    }

    private void GradOff() { if (!_gradActive) return; _gradActive = false; _gradA = _gradB = null; _gradApplied = false; if (_gradBar is not null) _gradBar.IsVisible = false; }

    private void EnsureGradBar()
    {
        if (_gradBar is not null) return;
        _gradPreview = new ContentControl(); _gradStyle = new ComboBox { Width = 130, MinHeight = 34 };
        _gradStyle.SelectionChanged += (_, _) => { if (_gradBusy || _gradStyle.SelectedIndex < 0) return; _gradSpec.Style = (GradientStyle)_gradStyle.SelectedIndex; RefreshGradBar(); };
        var edit = new Button { Content = Loc.T("img.gradt.edit") }; edit.Classes.Add("dlg");
        edit.Click += async (_, _) => { if (TopLevel.GetTopLevel(this) is Window w && await ExtraDialogs.PickGradientAsync(w, _gradSpec) is { } s) { _gradSpec = s; RefreshGradBar(); } };
        var rev = new Button { Content = Loc.T("img.gradt.reverse") }; rev.Classes.Add("dlg");
        rev.Click += (_, _) => { _gradSpec.Stops = [.. _gradSpec.Normalized().Stops.Select(s => s with { Pos = 1 - s.Pos }).OrderBy(s => s.Pos)]; RefreshGradBar(); };
        var presets = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = 250 };
        foreach (var (id, make) in GradPresets)
        {
            var pid = id; var mk = make;
            var spec = new GradientSpec { Stops = [.. mk(Fg, _tools.BackgroundColor)] };
            var b = new Button { Content = GradSwatch(spec, 46, 20, 5), Padding = new Thickness(2), Margin = new Thickness(0, 0, 4, 4), Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
            ToolTip.SetTip(b, Loc.T("img.gradt.p." + pid));
            b.Click += (_, _) => { _gradSpec.Stops = [.. mk(Fg, _tools.BackgroundColor)]; RefreshGradBar(); };
            presets.Children.Add(b);
        }
        var hint = new TextBlock { Text = Loc.T("img.gradt.hint"), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 280, TextWrapping = TextWrapping.Wrap }; hint.Classes.Add("hint");
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(_gradStyle); sp.Children.Add(_gradPreview); sp.Children.Add(edit); sp.Children.Add(rev); sp.Children.Add(presets); sp.Children.Add(hint);
        _gradBar = new Border { Child = sp, IsVisible = false }; _gradBar.Classes.Add("group"); OptionsPanel.Children.Add(_gradBar);
    }

    private void RefreshGradBar()
    {
        if (_gradPreview is null || _gradStyle is null) return;
        _gradPreview.Content = GradSwatch(_gradSpec, 150, 26, 7);
        _gradBusy = true; var sel = (int)_gradSpec.Style; _gradStyle.Items.Clear();
        foreach (var st in Enum.GetValues<GradientStyle>())
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(new Border { CornerRadius = new CornerRadius(5), ClipToBounds = true, Child = new Avalonia.Controls.Image { Source = StyleThumb(_gradSpec, st), Width = 44, Height = 28 } });
            row.Children.Add(new TextBlock { Text = Loc.T("img.grad." + st.ToString().ToLowerInvariant()), VerticalAlignment = VerticalAlignment.Center });
            _gradStyle.Items.Add(new ComboBoxItem { Content = row });
        }
        _gradStyle.SelectedIndex = sel; _gradBusy = false;
    }

    private bool GradLive => (long)_doc.Width * _doc.Height <= 6_000_000;

    private void GradDown(double x, double y) { _gradA = new Point(x, y); _gradB = _gradA; _gradApplied = false; Canvas.InvalidateVisual(); }

    private void GradMove(double x, double y)
    {
        if (_gradA is not { } a) return; _gradB = new Point(x, y);
        if (GradLive && (Math.Abs(x - a.X) + Math.Abs(y - a.Y)) > 2 * Px)
        {
            if (_gradApplied) _doc.Undo();
            _doc.PaintGradient(_gradSpec, a.X, a.Y, x, y); _gradApplied = true;
        }
        Canvas.InvalidateVisual();
    }

    private void GradUp(double x, double y)
    {
        if (_gradA is { } a && !_gradApplied && (Math.Abs(x - a.X) + Math.Abs(y - a.Y)) > 2 * Px) _doc.PaintGradient(_gradSpec, a.X, a.Y, x, y);
        _gradA = _gradB = null; _gradApplied = false; Canvas.InvalidateVisual();
    }

    private void GradOverlay(DrawingContext ctx, Func<Point, Point> toScreen)
    {
        if (_gradA is not { } a || _gradB is not { } b) return;
        var pa = toScreen(a); var pb = toScreen(b); if (Math.Abs(pb.X - pa.X) + Math.Abs(pb.Y - pa.Y) < 2) { DrawHandle(ctx, pa, 6, true); return; }
        ctx.DrawLine(HaloPen, pa, pb);
        var brush = LinearBrush(_gradSpec, new RelativePoint(pa, RelativeUnit.Absolute), new RelativePoint(pb, RelativeUnit.Absolute));
        ctx.DrawLine(new Pen(brush, 3, lineCap: PenLineCap.Round), pa, pb);
        if (_gradSpec.Style is GradientStyle.Linear)
            foreach (var s in _gradSpec.Normalized().Stops) { var p = new Point(pa.X + (pb.X - pa.X) * s.Pos, pa.Y + (pb.Y - pa.Y) * s.Pos); ctx.DrawEllipse(new SolidColorBrush(Color.FromArgb(255, s.R, s.G, s.B)), WhitePen, p, 4.5, 4.5); }
        DrawHandle(ctx, pa, 6, false); DrawHandle(ctx, pb, 6, true);
    }

    // ══ Ritaglio in prospettiva ═══════════════════════════════════════════════════
    private bool _perspActive;
    private (double x, double y)[] _quad = new (double, double)[4];
    private int _perspDrag = -1; private Point _perspLast; private bool _perspMove;
    private Border? _perspBar; private Avalonia.Controls.Image? _perspThumb; private TextBlock? _perspSize; private DispatcherTimer? _perspTimer; private bool _perspDirty;

    private void ResetQuad()
    {
        double mx = _doc.Width * 0.1, my = _doc.Height * 0.1;
        _quad = [(mx, my), (_doc.Width - mx, my), (_doc.Width - mx, _doc.Height - my), (mx, _doc.Height - my)];
    }

    private void ActivatePersp()
    {
        SelectTool(ToolKind.Picker); _perspActive = true; ResetQuad(); EnsurePerspBar(); _perspBar!.IsVisible = true; RefreshOptionsBar();
        foreach (var b in ToolButtons()) b.Classes.Set("active", b.Tag as string == "Persp");
        Canvas.Cursor = new Cursor(StandardCursorType.Arrow);
        Canvas.DragDown = PerspDown; Canvas.DragMove = PerspMove; Canvas.DragUp = (_, _) => { _perspDrag = -1; _perspMove = false; };
        Canvas.HoverMove = PerspHover; Canvas.Overlay = PerspOverlay; _perspDirty = true; _perspTimer!.Start(); Canvas.InvalidateVisual();
    }

    private void PerspOff() { if (!_perspActive) return; _perspActive = false; _perspTimer?.Stop(); if (_perspBar is not null) _perspBar.IsVisible = false; }

    private void EnsurePerspBar()
    {
        if (_perspBar is not null) return;
        _perspThumb = new Avalonia.Controls.Image { Width = 150, Height = 90, Stretch = Stretch.Uniform };
        var thumbFrame = new Border { Width = 156, Height = 96, CornerRadius = new CornerRadius(8), ClipToBounds = true, Background = CheckerBrush(), BorderBrush = new SolidColorBrush(Color.Parse("#33000000")), BorderThickness = new Thickness(1), Child = _perspThumb };
        _perspSize = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Opacity = 0.75 };
        Button B(string key, Action act, bool primary = false) { var b = new Button { Content = Loc.T(key) }; b.Classes.Add("dlg"); if (primary) b.Classes.Add("primary"); b.Click += (_, _) => act(); return b; }
        var hint = new TextBlock { Text = Loc.T("img.persp.hint"), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 260, TextWrapping = TextWrapping.Wrap }; hint.Classes.Add("hint");
        var info = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = Loc.T("img.persp.preview"), FontWeight = FontWeight.SemiBold, Opacity = 0.7 }, _perspSize } };
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(thumbFrame); sp.Children.Add(info); sp.Children.Add(B("img.persp.apply", ApplyPersp, true)); sp.Children.Add(B("img.persp.cancel", CancelPersp)); sp.Children.Add(B("img.persp.reset", () => { ResetQuad(); _perspDirty = true; Canvas.InvalidateVisual(); })); sp.Children.Add(hint);
        _perspBar = new Border { Child = sp, IsVisible = false }; _perspBar.Classes.Add("group"); OptionsPanel.Children.Add(_perspBar);
        _perspTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; _perspTimer.Tick += (_, _) => { if (_perspDirty) { _perspDirty = false; RefreshPerspPreview(); } };
    }

    private void RefreshPerspPreview()
    {
        if (!_perspActive || _perspThumb is null) return;
        var (w, h, rgba) = _doc.PerspectivePreview(_quad, 150); var (nw, nh) = Homography.NaturalSize(_quad);
        var bgra = new byte[rgba.Length];
        for (var i = 0; i < rgba.Length; i += 4) { var a = rgba[i + 3]; bgra[i] = (byte)(rgba[i + 2] * a / 255); bgra[i + 1] = (byte)(rgba[i + 1] * a / 255); bgra[i + 2] = (byte)(rgba[i] * a / 255); bgra[i + 3] = a; }
        var bmp = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
        using (var fb = bmp.Lock()) System.Runtime.InteropServices.Marshal.Copy(bgra, 0, fb.Address, bgra.Length);
        _perspThumb.Source = bmp; _perspSize!.Text = string.Format(Loc.T("img.persp.size"), nw, nh);
    }

    private void ApplyPersp() { if (!_perspActive) return; var q = _quad.ToArray(); PerspOff(); _doc.PerspectiveCrop(q); SelectTool(ToolKind.Picker); Canvas.FitToView(); }
    private void CancelPersp() { if (!_perspActive) return; PerspOff(); SelectTool(ToolKind.Picker); Canvas.InvalidateVisual(); }

    private bool PerspKey(Key key)
    {
        if (!_perspActive) return false;
        if (key == Key.Enter) { ApplyPersp(); return true; }
        if (key == Key.Escape) { CancelPersp(); return true; }
        return false;
    }

    private int PerspHit(double x, double y)
    {
        var tol = 14 * Px; var best = -1; var bd = double.MaxValue;
        for (var i = 0; i < 4; i++) { var d = Math.Sqrt((x - _quad[i].x) * (x - _quad[i].x) + (y - _quad[i].y) * (y - _quad[i].y)); if (d <= tol && d < bd) { bd = d; best = i; } }
        return best;
    }

    private bool InsideQuad(double x, double y)
    {
        var inside = false;
        for (int i = 0, j = 3; i < 4; j = i++) if ((_quad[i].y > y) != (_quad[j].y > y) && x < (_quad[j].x - _quad[i].x) * (y - _quad[i].y) / (_quad[j].y - _quad[i].y) + _quad[i].x) inside = !inside;
        return inside;
    }

    private void PerspHover(double x, double y) =>
        Canvas.Cursor = new Cursor(PerspHit(x, y) >= 0 ? StandardCursorType.Hand : InsideQuad(x, y) ? StandardCursorType.SizeAll : StandardCursorType.Arrow);

    private void PerspDown(double x, double y) { _perspDrag = PerspHit(x, y); _perspMove = _perspDrag < 0 && InsideQuad(x, y); _perspLast = new Point(x, y); Canvas.InvalidateVisual(); }

    private void PerspMove(double x, double y)
    {
        if (_perspDrag >= 0) _quad[_perspDrag] = (Math.Clamp(x, -_doc.Width * 0.5, _doc.Width * 1.5), Math.Clamp(y, -_doc.Height * 0.5, _doc.Height * 1.5));
        else if (_perspMove) { double dx = x - _perspLast.X, dy = y - _perspLast.Y; for (var i = 0; i < 4; i++) _quad[i] = (_quad[i].x + dx, _quad[i].y + dy); }
        else return;
        _perspLast = new Point(x, y); _perspDirty = true; Canvas.InvalidateVisual();
    }

    private void PerspOverlay(DrawingContext ctx, Func<Point, Point> toScreen)
    {
        var s = _quad.Select(p => toScreen(new Point(p.x, p.y))).ToArray();
        // zona esterna oscurata (regola pari-dispari: rettangolo meno quadrilatero)
        var dim = new StreamGeometry();
        using (var c = dim.Open())
        {
            c.SetFillRule(FillRule.EvenOdd);
            var b = Canvas.Bounds; c.BeginFigure(new Point(0, 0), true); c.LineTo(new Point(b.Width, 0)); c.LineTo(new Point(b.Width, b.Height)); c.LineTo(new Point(0, b.Height)); c.EndFigure(true);
            c.BeginFigure(s[0], true); c.LineTo(s[1]); c.LineTo(s[2]); c.LineTo(s[3]); c.EndFigure(true);
        }
        ctx.DrawGeometry(new SolidColorBrush(Color.FromArgb(120, 20, 16, 8)), null, dim);
        // griglia dei terzi in prospettiva
        var hm = new Homography(_quad); var grid = new Pen(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), 1);
        for (var k = 1; k <= 2; k++)
        {
            var t = k / 3.0; var (ax, ay) = hm.Map(t, 0); var (bx, by) = hm.Map(t, 1); ctx.DrawLine(grid, toScreen(new Point(ax, ay)), toScreen(new Point(bx, by)));
            (ax, ay) = hm.Map(0, t); (bx, by) = hm.Map(1, t); ctx.DrawLine(grid, toScreen(new Point(ax, ay)), toScreen(new Point(bx, by)));
        }
        // contorno a due strati (alone scuro + bianco + filo oro)
        var outline = new StreamGeometry(); using (var c = outline.Open()) { c.BeginFigure(s[0], false); c.LineTo(s[1]); c.LineTo(s[2]); c.LineTo(s[3]); c.EndFigure(true); }
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), 4.5, lineJoin: PenLineJoin.Round), outline);
        ctx.DrawGeometry(null, new Pen(Brushes.White, 2.2, lineJoin: PenLineJoin.Round), outline);
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#C9A24E")), 1, new DashStyle([4, 4], 0), lineJoin: PenLineJoin.Round), outline);
        for (var i = 0; i < 4; i++) DrawHandle(ctx, s[i], 7, i == _perspDrag);
    }
}
