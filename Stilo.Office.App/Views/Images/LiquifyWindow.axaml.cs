using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Liquify: deforma il livello attivo trascinando (spingi, vortice, gonfia, pinza, ricostruisci).</summary>
public sealed partial class LiquifyWindow : Window
{
    private readonly ImageDoc _doc = null!;
    private readonly LiquifySession _session = null!;
    private readonly byte[] _buf = [];
    private readonly WriteableBitmap _bmp = null!;
    private Point? _last;

    public LiquifyWindow() => InitializeComponent();

    public LiquifyWindow(ImageDoc doc) : this()
    {
        _doc = doc; _session = new LiquifySession(doc.Active.Pixels, doc.Width, doc.Height);
        _buf = (byte[])doc.Active.Pixels.Clone();
        _bmp = new WriteableBitmap(new PixelSize(doc.Width, doc.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        View.Source = _bmp; Push();
    }

    private void Push()
    {
        using var fb = _bmp.Lock(); var n = _doc.Width * _doc.Height; var row = new byte[n * 4];
        for (var i = 0; i < n; i++)
        {
            var o = i * 4; var a = _buf[o + 3];
            row[o] = (byte)(_buf[o + 2] * a / 255); row[o + 1] = (byte)(_buf[o + 1] * a / 255); row[o + 2] = (byte)(_buf[o] * a / 255); row[o + 3] = a;
        }
        if (fb.RowBytes == _doc.Width * 4) System.Runtime.InteropServices.Marshal.Copy(row, 0, fb.Address, row.Length);
        else for (var y = 0; y < _doc.Height; y++) System.Runtime.InteropServices.Marshal.Copy(row, y * _doc.Width * 4, fb.Address + y * fb.RowBytes, _doc.Width * 4);
        View.InvalidateVisual();
    }

    private Point? ToImage(Point p)
    {
        var b = View.Bounds; if (b.Width <= 0) return null;
        var s = Math.Min(b.Width / _doc.Width, b.Height / _doc.Height);
        var ox = (b.Width - _doc.Width * s) / 2; var oy = (b.Height - _doc.Height * s) / 2;
        return new Point((p.X - ox) / s, (p.Y - oy) / s);
    }

    private double Scale() { var b = View.Bounds; return Math.Min(b.Width / _doc.Width, b.Height / _doc.Height); }

    private void Stroke(Point from, Point to)
    {
        var mode = (LiquifyMode)Math.Max(0, ModeBox.SelectedIndex);
        var size = SizeSl.Value / Math.Max(0.2, Scale() > 1 ? 1 : 1); var str = StrSl.Value / 100;
        var (x0, y0, x1, y1) = _session.Brush(mode, to.X, to.Y, size, mode == LiquifyMode.Push ? str * 1.0 : str, to.X - from.X, to.Y - from.Y);
        _session.Render(_buf, x0, y0, x1, y1); Push();
    }

    private void OnDown(object? s, PointerPressedEventArgs e)
    {
        if (ToImage(e.GetPosition(View)) is not { } p) return;
        _last = p; e.Pointer.Capture(View);
        if (ModeBox.SelectedIndex != 0) Stroke(p, p);
    }

    private void OnMove(object? s, PointerEventArgs e)
    {
        if (_last is not { } l || ToImage(e.GetPosition(View)) is not { } p) return;
        var mode = ModeBox.SelectedIndex;
        if (mode == 0) { if (Math.Abs(p.X - l.X) + Math.Abs(p.Y - l.Y) < 1) return; Stroke(l, p); _last = p; }
        else Stroke(p, p);
    }

    private void OnUp(object? s, PointerReleasedEventArgs e) { _last = null; e.Pointer.Capture(null); }

    private void OnReset(object? s, RoutedEventArgs e) { _session.Reset(); Array.Copy(_doc.Active.Pixels, _buf, _buf.Length); Push(); }
    private void OnCancel(object? s, RoutedEventArgs e) => Close(false);
    private void OnOk(object? s, RoutedEventArgs e) { if (_session.IsModified) _doc.ApplyLiquify(_buf); Close(true); }
}
