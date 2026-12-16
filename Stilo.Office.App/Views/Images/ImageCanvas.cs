using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using SelectionMode = Stilo.Office.Images.Engine.SelectionMode;
using System.Runtime.InteropServices;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>
/// Superficie di disegno: mostra il documento (scacchiera + bitmap composta), gestisce zoom, pan e inoltra
/// i puntatori al <see cref="ToolController"/> della libreria. Nessuna logica di elaborazione immagini qui.
/// </summary>
public sealed class ImageCanvas : Control
{
    private static readonly IBrush Backdrop = new SolidColorBrush(Color.Parse("#EFE9DA"));
    private static readonly IBrush CheckA = new SolidColorBrush(Color.Parse("#FFFFFF"));
    private static readonly IBrush CheckB = new SolidColorBrush(Color.Parse("#E9E3D3"));
    private static readonly IPen FramePen = new Pen(new SolidColorBrush(Color.Parse("#C9BFA6")), 1);

    private ImageDoc? _doc;
    private WriteableBitmap? _bitmap;
    private byte[] _buffer = [];
    private bool _panning;
    private Point _panStart;
    private Point _originStart;
    private bool _fitPending = true;
    private bool _userView;
    private Size _lastFit;
    /// <summary>Se impostata, il clic sinistro viene passato qui (coordinate immagine) invece che allo strumento (usata dal Testo).</summary>
    /// <summary>Modalità di selezione di base (dalla barra opzioni); null = Sostituisci. Maiusc/Alt la sovrascrivono.</summary>
    public SelectionMode? BaseMode { get; set; }
    /// <summary>Movimento del puntatore in coordinate immagine (per anteprime come il lazo a punti).</summary>
    public Action<double, double>? HoverMove { get; set; }
    public Action<double, double>? Intercept { get; set; }
    /// <summary>Trascinamento personalizzato (forme): Down/Move/Up in coordinate immagine; <see cref="Overlay"/> disegna l'anteprima.</summary>
    /// <summary>Alt+clic (es. sorgente del timbro clone): restituisce true se gestito.</summary>
    public Func<double, double, bool>? AltDown { get; set; }
    public Action<double, double>? DragDown { get; set; }
    public Action<double, double>? DragMove { get; set; }
    public Action<double, double>? DragUp { get; set; }
    public Action<DrawingContext, Func<Point, Point>>? Overlay { get; set; }
    private bool _customDrag;

    // Righelli, guide e griglia
    public const double RulerSize = 20;
    public bool ShowRulers { get; set; }
    /// <summary>Unità dei righelli: 0 pixel, 1 centimetri, 2 pollici (usano la risoluzione del documento, 72 se non impostata).</summary>
    public int RulerUnit { get; set; }
    public bool ShowGrid { get; set; }
    public bool SnapToGuides { get; set; } = true;
    public double GridSize { get; set; } = 32;
    public List<(bool horizontal, double pos)> Guides { get; } = [];
    private int _guideDrag = -1;
    private static readonly IPen GuidePen = new Pen(new SolidColorBrush(Color.Parse("#2BB5C9")), 1);
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.Parse("#40000000")), 1);
    private static readonly IBrush RulerBg = new SolidColorBrush(Color.Parse("#F4EFE2"));
    private static readonly IBrush RulerInk = new SolidColorBrush(Color.Parse("#6B6558"));
    private static readonly IPen RulerTick = new Pen(new SolidColorBrush(Color.Parse("#9A9382")), 1);

    private WriteableBitmap? _ants;
    private int[] _boundary = [];
    private byte[] _antsBuf = [];
    private int _phase;
    private readonly DispatcherTimer _antsTimer = new() { Interval = TimeSpan.FromMilliseconds(170) };

    public double Zoom { get; private set; } = 1;
    public Point Origin { get; private set; }
    public ToolController? Tools { get; private set; }

    public event Action<int, int>? PointerImagePosition;
    public event Action? ViewChanged;

    public ImageCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        Cursor = new Cursor(StandardCursorType.Cross);
        _antsTimer.Tick += (_, _) => { _phase++; PaintAnts(); InvalidateVisual(); };
    }

    public void Attach(ImageDoc doc, ToolController tools)
    {
        if (_doc is not null) { _doc.Changed -= OnDocChanged; _doc.SelectionChanged -= RebuildAnts; }
        _doc = doc;
        Tools = tools;
        _doc.Changed += OnDocChanged;
        _doc.SelectionChanged += RebuildAnts;
        _fitPending = true;
        RebuildBitmap();
        InvalidateVisual();
    }

    private void OnDocChanged()
    {
        if (_doc is null) return;
        if (_bitmap is null || _bitmap.PixelSize.Width != _doc.Width || _bitmap.PixelSize.Height != _doc.Height)
        {
            RebuildBitmap();
            _fitPending = true;
        }
        else
        {
            UploadPixels();
        }
        InvalidateVisual();
    }

    private void RebuildBitmap()
    {
        if (_doc is null) return;
        _bitmap = new WriteableBitmap(new PixelSize(_doc.Width, _doc.Height), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Premul);
        _buffer = new byte[_doc.Width * _doc.Height * 4];
        UploadPixels();
    }

    private void UploadPixels()
    {
        if (_doc is null || _bitmap is null) return;
        _doc.ComposeBgraPremultiplied(_buffer);
        using var fb = _bitmap.Lock();
        var rowBytes = _doc.Width * 4;
        for (var y = 0; y < _doc.Height; y++)
            Marshal.Copy(_buffer, y * rowBytes, fb.Address + y * fb.RowBytes, rowBytes);
    }

    // ── Vista ───────────────────────────────────────────────────────────────────

    public void FitToView() { _userView = false; FitToView(Bounds.Size); }

    /// <summary>Centra la vista sul punto (pixel immagine) mantenendo lo zoom.</summary>
    public void CenterOn(double ix, double iy)
    {
        _userView = true;
        Origin = new Point(Bounds.Width / 2 - ix * Zoom, Bounds.Height / 2 - iy * Zoom);
        InvalidateVisual();
    }

    /// <summary>Parte di immagine visibile (pixel immagine), non ritagliata ai bordi del documento.</summary>
    public Rect VisibleImageRect() => new(-Origin.X / Zoom, -Origin.Y / Zoom, Bounds.Width / Zoom, Bounds.Height / Zoom);

    private void FitToView(Size area)
    {
        _lastFit = area;
        if (_doc is null || area.Width < 10 || area.Height < 10) return;
        var z = Math.Min((area.Width - 48) / _doc.Width, (area.Height - 48) / _doc.Height);
        SetZoom(Math.Clamp(z, 0.02, 4), new Point(area.Width / 2, area.Height / 2));
        Origin = new Point((area.Width - _doc.Width * Zoom) / 2, (area.Height - _doc.Height * Zoom) / 2);
        _fitPending = false;
        InvalidateVisual();
        ViewChanged?.Invoke();
    }

    public void ActualSize()
    {
        SetZoom(1, new Point(Bounds.Width / 2, Bounds.Height / 2));
        InvalidateVisual();
    }

    public void ZoomBy(double factor) =>
        SetZoom(Zoom * factor, new Point(Bounds.Width / 2, Bounds.Height / 2));

    private void SetZoom(double zoom, Point anchor)
    {
        _userView = true;
        zoom = Math.Clamp(zoom, 0.02, 32);
        // Mantiene fermo il punto sotto l'ancora.
        var ix = (anchor.X - Origin.X) / Zoom;
        var iy = (anchor.Y - Origin.Y) / Zoom;
        Zoom = zoom;
        RenderOptions.SetBitmapInterpolationMode(this, Zoom >= 2 ? BitmapInterpolationMode.None : BitmapInterpolationMode.MediumQuality);
        Origin = new Point(anchor.X - ix * Zoom, anchor.Y - iy * Zoom);
        InvalidateVisual();
        ViewChanged?.Invoke();
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var s = base.ArrangeOverride(finalSize);
        if (_fitPending || (!_userView && finalSize != _lastFit)) FitToView(finalSize);
        return s;
    }

    // ── Rendering ───────────────────────────────────────────────────────────────

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Backdrop, new Rect(Bounds.Size));
        if (_doc is null || _bitmap is null) return;

        var dest = new Rect(Origin.X, Origin.Y, _doc.Width * Zoom, _doc.Height * Zoom);
        using (context.PushClip(dest.Intersect(new Rect(Bounds.Size))))
        {
            DrawChecker(context, dest);
            context.DrawImage(_bitmap, new Rect(0, 0, _doc.Width, _doc.Height), dest);
        }
        if (_ants is not null && _doc.HasSelection)
            using (context.PushClip(dest.Intersect(new Rect(Bounds.Size))))
                context.DrawImage(_ants, new Rect(0, 0, _doc.Width, _doc.Height), dest);
        if (Overlay is { } ov)
            using (context.PushClip(dest.Intersect(new Rect(Bounds.Size))))
                ov(context, p => new Point(Origin.X + p.X * Zoom, Origin.Y + p.Y * Zoom));
        context.DrawRectangle(null, FramePen, dest.Inflate(0.5));
        DrawGuides(context, dest);
        if (ShowRulers) DrawRulers(context);
    }

    private void DrawGuides(DrawingContext context, Rect dest)
    {
        if (_doc is null) return;
        using var _ = context.PushClip(new Rect(Bounds.Size));
        if (ShowGrid && GridSize * Zoom >= 6)
        {
            for (var x = 0.0; x <= _doc.Width; x += GridSize) { var sx = Origin.X + x * Zoom; context.DrawLine(GridPen, new Point(sx, dest.Top), new Point(sx, dest.Bottom)); }
            for (var y = 0.0; y <= _doc.Height; y += GridSize) { var sy = Origin.Y + y * Zoom; context.DrawLine(GridPen, new Point(dest.Left, sy), new Point(dest.Right, sy)); }
        }
        foreach (var (hor, pos) in Guides)
        {
            if (hor) { var sy = Origin.Y + pos * Zoom; context.DrawLine(GuidePen, new Point(0, sy), new Point(Bounds.Width, sy)); }
            else { var sx = Origin.X + pos * Zoom; context.DrawLine(GuidePen, new Point(sx, 0), new Point(sx, Bounds.Height)); }
        }
    }

    private void DrawRulers(DrawingContext context)
    {
        var w = Bounds.Width; var h = Bounds.Height; var tf = new Typeface("Segoe UI");
        context.FillRectangle(RulerBg, new Rect(0, 0, w, RulerSize)); context.FillRectangle(RulerBg, new Rect(0, 0, RulerSize, h));
        var dpi = _doc is { Dpi: >= 1 } ? _doc.Dpi : 72; var k = RulerUnit switch { 1 => dpi / 2.54, 2 => dpi, _ => 1.0 }; var z = Zoom * k;
        double step = 1; foreach (var s in (RulerUnit == 0 ? new[] { 1.0, 2, 5, 10, 20, 50, 100, 200, 500, 1000, 2000, 5000 } : new[] { 0.1, 0.2, 0.5, 1, 2, 5, 10, 20, 50, 100, 200, 500 })) { step = s; if (s * z >= 50) break; }
        var minor = step / 5;
        string Lbl(double v) => RulerUnit == 0 ? ((int)Math.Round(v)).ToString() : Math.Round(v, 2).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        for (var v = Math.Floor((RulerSize - Origin.X) / z / minor) * minor; Origin.X + v * z < w; v += minor)
        {
            var sx = Origin.X + v * z; if (sx < RulerSize) continue; var major = Math.Abs(v / step - Math.Round(v / step)) < 1e-6;
            context.DrawLine(RulerTick, new Point(sx, RulerSize), new Point(sx, major ? 4 : RulerSize - 6));
            if (major) context.DrawText(new FormattedText(Lbl(v), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 9, RulerInk), new Point(sx + 2, 2));
        }
        for (var v = Math.Floor((RulerSize - Origin.Y) / z / minor) * minor; Origin.Y + v * z < h; v += minor)
        {
            var sy = Origin.Y + v * z; if (sy < RulerSize) continue; var major = Math.Abs(v / step - Math.Round(v / step)) < 1e-6;
            context.DrawLine(RulerTick, new Point(RulerSize, sy), new Point(major ? 4 : RulerSize - 6, sy));
            if (major) { using (context.PushTransform(Matrix.CreateTranslation(2, sy + 2))) using (context.PushTransform(Matrix.CreateRotation(Math.PI / 2) * Matrix.CreateTranslation(0, 0))) { } context.DrawText(new FormattedText(Lbl(v), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 9, RulerInk), new Point(1, sy + 1)); }
        }
        context.DrawRectangle(RulerBg, null, new Rect(0, 0, RulerSize, RulerSize));
    }

    private void DrawChecker(DrawingContext context, Rect dest)
    {
        context.FillRectangle(CheckA, dest);
        const double cell = 10;
        var view = dest.Intersect(new Rect(Bounds.Size));
        var x0 = Math.Floor((view.X - dest.X) / cell);
        var y0 = Math.Floor((view.Y - dest.Y) / cell);
        for (var y = y0; dest.Y + y * cell < view.Bottom; y++)
            for (var x = x0; dest.X + x * cell < view.Right; x++)
            {
                if (((int)x + (int)y) % 2 == 0) continue;
                context.FillRectangle(CheckB, new Rect(dest.X + x * cell, dest.Y + y * cell, cell, cell).Intersect(dest));
            }
    }

    // ── Selezione (formiche in marcia) ───────────────────────────────────────────

    private static SelectionMode ModeOf(KeyModifiers m) =>
        m.HasFlag(KeyModifiers.Shift) && m.HasFlag(KeyModifiers.Alt) ? SelectionMode.Intersect :
        m.HasFlag(KeyModifiers.Shift) ? SelectionMode.Add :
        m.HasFlag(KeyModifiers.Alt) ? SelectionMode.Subtract : SelectionMode.Replace;

    /// <summary>Ricalcola il contorno della selezione; anima solo se l'immagine non è enorme.</summary>
    private void RebuildAnts()
    {
        if (_doc?.SelectionMask is not { } mask)
        {
            _ants = null; _boundary = []; _antsTimer.Stop();
            return;
        }
        int w = _doc.Width, h = _doc.Height;
        var list = new List<int>();
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var i = y * w + x;
                if (mask[i] < 128) continue;
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1 || mask[i - 1] < 128 || mask[i + 1] < 128 || mask[i - w] < 128 || mask[i + w] < 128)
                    list.Add(i);
            }
        _boundary = list.ToArray();
        if (_ants is null || _ants.PixelSize.Width != w || _ants.PixelSize.Height != h)
        {
            _ants = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            _antsBuf = new byte[w * h * 4];
        }
        else Array.Clear(_antsBuf);
        PaintAnts();
        if ((long)w * h <= 2_000_000 && !_antsTimer.IsEnabled) _antsTimer.Start();
        InvalidateVisual();
    }

    private void PaintAnts()
    {
        if (_ants is null || _doc is null) return;
        var w = _doc.Width;
        if (_antsBuf.Length != w * _doc.Height * 4 || _ants.PixelSize.Width != w || _ants.PixelSize.Height != _doc.Height) { RebuildAnts(); return; }
        if (_boundary.Length > 0 && _boundary[^1] >= w * _doc.Height) { RebuildAnts(); return; }
        foreach (var i in _boundary)
        {
            var on = ((i % w + i / w + _phase) / 3) % 2 == 0;
            var v = (byte)(on ? 0 : 255);
            var o = i * 4;
            _antsBuf[o] = _antsBuf[o + 1] = _antsBuf[o + 2] = v; _antsBuf[o + 3] = 255;
        }
        using var fb = _ants.Lock();
        for (var y = 0; y < _doc.Height; y++)
            Marshal.Copy(_antsBuf, y * w * 4, fb.Address + y * fb.RowBytes, w * 4);
    }

    // ── Puntatore ───────────────────────────────────────────────────────────────

    private (double x, double y) ToImage(Point p)
    {
        double x = (p.X - Origin.X) / Zoom, y = (p.Y - Origin.Y) / Zoom;
        if (SnapToGuides && _guideDrag < 0)
        {
            var tol = 6 / Zoom;
            foreach (var (hor, pos) in Guides) { if (hor) { if (Math.Abs(y - pos) <= tol) y = pos; } else if (Math.Abs(x - pos) <= tol) x = pos; }
            if (ShowGrid && GridSize * Zoom >= 6) { var gx = Math.Round(x / GridSize) * GridSize; var gy = Math.Round(y / GridSize) * GridSize; if (Math.Abs(x - gx) <= tol) x = gx; if (Math.Abs(y - gy) <= tol) y = gy; }
        }
        return (x, y);
    }

    private int GuideAt(Point p)
    {
        for (var i = 0; i < Guides.Count; i++) { var (hor, pos) = Guides[i]; if (hor ? Math.Abs(p.Y - (Origin.Y + pos * Zoom)) <= 4 : Math.Abs(p.X - (Origin.X + pos * Zoom)) <= 4) return i; }
        return -1;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var props = e.GetCurrentPoint(this).Properties;
        var p = e.GetPosition(this);

        if (props.IsMiddleButtonPressed || (props.IsLeftButtonPressed && Tools?.Tool == ToolKind.Pan))
        {
            _panning = true;
            _panStart = p;
            _originStart = Origin;
            e.Pointer.Capture(this);
            Cursor = new Cursor(StandardCursorType.SizeAll);
            return;
        }

        if (props.IsLeftButtonPressed && _doc is not null)
        {
            var gi = -1;
            if (ShowRulers && p.Y < RulerSize && p.X >= RulerSize) { Guides.Add((true, (p.Y - Origin.Y) / Zoom)); gi = Guides.Count - 1; }
            else if (ShowRulers && p.X < RulerSize && p.Y >= RulerSize) { Guides.Add((false, (p.X - Origin.X) / Zoom)); gi = Guides.Count - 1; }
            else if (Tools?.Tool == ToolKind.Move && (e.KeyModifiers & KeyModifiers.Control) != 0) gi = GuideAt(p);
            if (gi >= 0) { _guideDrag = gi; e.Pointer.Capture(this); e.Handled = true; Cursor = new Cursor(Guides[gi].horizontal ? StandardCursorType.SizeNorthSouth : StandardCursorType.SizeWestEast); InvalidateVisual(); return; }
        }

        if (props.IsRightButtonPressed && Tools is { Tool: ToolKind.Picker } && _doc is not null)
        {
            var (rx, ry) = ToImage(p);
            Tools.PickSecondary = true;
            try { Tools.Down(rx, ry); } finally { Tools.PickSecondary = false; }
            e.Handled = true; return;
        }

        if (props.IsLeftButtonPressed && Tools is not null)
        {
            var (x, y) = ToImage(p);
            if (AltDown is { } alt && (e.KeyModifiers & KeyModifiers.Alt) != 0 && alt(x, y)) { e.Handled = true; return; }
            if (Intercept is { } hook) { hook(x, y); e.Handled = true; return; }
            if (DragDown is { } dd) { _customDrag = true; e.Pointer.Capture(this); dd(x, y); e.Handled = true; return; }
            e.Pointer.Capture(this);
            Tools.Down(x, y, props.IsLeftButtonPressed ? (ModeOf(e.KeyModifiers) is var mm && mm == SelectionMode.Replace ? BaseMode ?? mm : mm) : SelectionMode.Replace);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var p0 = e.GetPosition(this);
        if (_guideDrag >= 0)
        {
            var g = Guides[_guideDrag]; Guides[_guideDrag] = (g.horizontal, g.horizontal ? (p0.Y - Origin.Y) / Zoom : (p0.X - Origin.X) / Zoom); InvalidateVisual(); return;
        }
        var p = p0;
        var (x, y) = ToImage(p);
        PointerImagePosition?.Invoke((int)Math.Floor(x), (int)Math.Floor(y));
        HoverMove?.Invoke(x, y);

        if (_panning)
        {
            Origin = new Point(_originStart.X + p.X - _panStart.X, _originStart.Y + p.Y - _panStart.Y);
            InvalidateVisual();
            return;
        }
        if (_customDrag) { DragMove?.Invoke(x, y); return; }
        Tools?.Move(x, y);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_guideDrag >= 0)
        {
            var g = Guides[_guideDrag]; var pp = e.GetPosition(this);
            var outside = _doc is null || g.pos < 0 || g.pos > (g.horizontal ? _doc.Height : _doc.Width) || (g.horizontal ? pp.Y < RulerSize : pp.X < RulerSize);
            if (outside) Guides.RemoveAt(_guideDrag);
            _guideDrag = -1; e.Pointer.Capture(null); Cursor = new Cursor(StandardCursorType.Cross); InvalidateVisual(); return;
        }
        if (_panning)
        {
            _panning = false;
            Cursor = new Cursor(StandardCursorType.Cross);
        }
        if (_customDrag)
        {
            _customDrag = false;
            var (ux, uy) = ToImage(e.GetPosition(this));
            DragUp?.Invoke(ux, uy);
            e.Pointer.Capture(null);
            return;
        }
        Tools?.Up();
        e.Pointer.Capture(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        SetZoom(Zoom * (e.Delta.Y > 0 ? 1.15 : 1 / 1.15), e.GetPosition(this));
        e.Handled = true;
    }
}
