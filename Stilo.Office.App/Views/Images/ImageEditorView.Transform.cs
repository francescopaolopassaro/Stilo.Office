using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Trasformazione libera interattiva (Ctrl+T): maniglie di scala, rotazione fuori dagli angoli, spostamento dentro. Invio conferma, Esc annulla.</summary>
public sealed partial class ImageEditorView
{
    private FreeTransform? _xf;
    private Border? _xfBar;
    private Action<double, double>? _oDown, _oMove, _oUp, _oHover;
    private Action<DrawingContext, Func<Point, Point>>? _oOverlay;
    private enum XfMode { None, Move, Rotate, Scale }
    private XfMode _xfMode; private int _hx, _hy; private double _xfStartAng, _xfStartRot, _grabX, _grabY, _startCx, _startCy;
    private bool _xfShift, _xfAlt;
    private int _xfKind; private ComboBox? _xfKinds; private int _qi = -1, _qj = -1; private (double x, double y)[]? _qStart;
    private static readonly IPen XfPen = new Pen(new SolidColorBrush(Color.Parse("#9C7434")), 1.5);

    private void StartFreeTransform()
    {
        if (_xf is not null) return;
        CommitText();
        HookMods();
        var xf = _doc.Active.IsGroup ? FreeTransform.ForGroup(_doc, _doc.Active) : new FreeTransform(_doc);
        if (!xf.IsValid) { StatusText.Text = Loc.T("img.xf.none"); return; }
        _xf = xf;
        _xfKind = 0; if (_xfKinds is not null) _xfKinds.SelectedIndex = 0;
        _oDown = Canvas.DragDown; _oMove = Canvas.DragMove; _oUp = Canvas.DragUp; _oHover = Canvas.HoverMove; _oOverlay = Canvas.Overlay;
        Canvas.DragDown = XfDown; Canvas.DragMove = XfMove; Canvas.DragUp = XfUp; Canvas.HoverMove = XfHover; Canvas.Overlay = XfOverlay;
        if (_xfBar is null)
        {
            var ok = new Button { Content = Loc.T("btn.ok") }; ok.Classes.Add("dlg"); ok.Classes.Add("primary"); ok.Click += (_, _) => EndFreeTransform(true);
            var no = new Button { Content = Loc.T("btn.cancel") }; no.Classes.Add("dlg"); no.Click += (_, _) => EndFreeTransform(false);
            var label = new TextBlock { Text = Loc.T("img.xf.hint"), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            label.Classes.Add("hint");
            var kinds = new ComboBox { MinHeight = 30, MinWidth = 130 };
            foreach (var k in new[] { "img.xf.k.free", "img.xf.k.distort", "img.xf.k.persp", "img.xf.k.skew" }) kinds.Items.Add(new ComboBoxItem { Content = Loc.T(k) });
            kinds.SelectedIndex = 0; kinds.SelectionChanged += (_, _) => _xfKind = Math.Max(0, kinds.SelectedIndex); _xfKinds = kinds;
            var sp = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8, Children = { kinds, label, ok, no } };
            _xfBar = new Border { Child = sp }; _xfBar.Classes.Add("group");
            OptionsPanel.Children.Add(_xfBar);
        }
        _xfBar.IsVisible = true; RefreshOptionsBar(); Canvas.InvalidateVisual();
    }

    private void EndFreeTransform(bool apply)
    {
        if (_xf is null) return;
        if (apply) _xf.Commit(); else _xf.Cancel();
        _xf = null; _xfMode = XfMode.None;
        Canvas.DragDown = _oDown; Canvas.DragMove = _oMove; Canvas.DragUp = _oUp; Canvas.HoverMove = _oHover; Canvas.Overlay = _oOverlay;
        if (_xfBar is not null) _xfBar.IsVisible = false;
        Canvas.Cursor = new Cursor(StandardCursorType.Cross); RefreshOptionsBar(); Canvas.InvalidateVisual();
    }

    private bool XfKey(Key key)
    {
        if (_xf is null) return false;
        if (key == Key.Enter) { EndFreeTransform(true); return true; }
        if (key == Key.Escape) { EndFreeTransform(false); return true; }
        return false;
    }

    private double Px => 1 / Math.Max(0.05, Canvas.Zoom);   // un pixel di schermo in unità immagine

    private (XfMode mode, int hx, int hy) XfHit(double x, double y)
    {
        if (_xf!.Quad is not null || _xfKind != 0)
        {
            var q = _xf.Corners(); double tl = 9 * Px;
            for (var i = 0; i < 4; i++) if (Math.Abs(q[i].x - x) <= tl && Math.Abs(q[i].y - y) <= tl) return (XfMode.Scale, QHx[i], QHy[i]);
            for (var i = 0; i < 4; i++) { var a = q[i]; var b = q[(i + 1) % 4]; if (Math.Abs((a.x + b.x) / 2 - x) <= tl && Math.Abs((a.y + b.y) / 2 - y) <= tl) return (XfMode.Scale, 10 + i, 0); }
            return InQuad(q, x, y) ? (XfMode.Move, 0, 0) : (XfMode.None, 0, 0);
        }
        var c = _xf!.Corners(); double tol = 9 * Px;
        (int, int)[] hs = [(-1, -1), (1, -1), (1, 1), (-1, 1), (0, -1), (1, 0), (0, 1), (-1, 0)];
        for (var i = 0; i < 8; i++)
        {
            var p = HandlePoint(hs[i].Item1, hs[i].Item2);
            if (Math.Abs(p.X - x) <= tol && Math.Abs(p.Y - y) <= tol) return (XfMode.Scale, hs[i].Item1, hs[i].Item2);
        }
        var (lx, ly) = ToLocal(x, y);
        if (Math.Abs(lx) <= _xf.Hw * Math.Abs(_xf.Sx) && Math.Abs(ly) <= _xf.Hh * Math.Abs(_xf.Sy)) return (XfMode.Move, 0, 0);
        return (XfMode.Rotate, 0, 0);
    }

    private static readonly int[] QHx = [-1, 1, 1, -1], QHy = [-1, -1, 1, 1];
    private static bool InQuad((double x, double y)[] q, double x, double y)
    {
        var inside = false;
        for (int i = 0, j = 3; i < 4; j = i++) if ((q[i].y > y) != (q[j].y > y) && x < (q[j].x - q[i].x) * (y - q[i].y) / (q[j].y - q[i].y) + q[i].x) inside = !inside;
        return inside;
    }

    private Point HandlePoint(int hx, int hy)
    {
        double cs = Math.Cos(_xf!.Rot), sn = Math.Sin(_xf.Rot); double lx = hx * _xf.Hw * _xf.Sx, ly = hy * _xf.Hh * _xf.Sy;
        return new Point(_xf.Cx + lx * cs - ly * sn, _xf.Cy + lx * sn + ly * cs);
    }

    private (double lx, double ly) ToLocal(double x, double y)
    {
        double cs = Math.Cos(-_xf!.Rot), sn = Math.Sin(-_xf.Rot); double dx = x - _xf.Cx, dy = y - _xf.Cy; return (dx * cs - dy * sn, dx * sn + dy * cs);
    }

    private void XfHover(double x, double y)
    {
        if (_xf is null) return;
        var (m, hx, hy) = XfHit(x, y);
        Canvas.Cursor = new Cursor(m switch
        {
            XfMode.Move => StandardCursorType.SizeAll,
            XfMode.Rotate => StandardCursorType.Hand,
            _ => hx != 0 && hy != 0 ? ((hx * hy > 0) ? StandardCursorType.TopLeftCorner : StandardCursorType.TopRightCorner) : hx != 0 ? StandardCursorType.SizeWestEast : StandardCursorType.SizeNorthSouth,
        });
    }

    private void XfDown(double x, double y)
    {
        if (_xf is null) return;
        var (m, hx, hy) = XfHit(x, y); _xfMode = m; _hx = hx; _hy = hy; _grabX = x; _grabY = y; _startCx = _xf.Cx; _startCy = _xf.Cy;
        _xfStartAng = Math.Atan2(y - _xf.Cy, x - _xf.Cx); _xfStartRot = _xf.Rot;
        if (_xfMode == XfMode.Scale && (_xfKind != 0 || _xf.Quad is not null)) { _xf.EnterQuad(); _qStart = ((double, double)[])_xf.Quad!.Clone(); _qi = _hx >= 10 ? _hx - 10 : Array.FindIndex(QHx.Zip(QHy).ToArray(), p => p.First == _hx && p.Second == _hy); _qj = _hx >= 10 ? 1 : 0; }
        else if (_xfMode == XfMode.Move && _xf.Quad is not null) _qStart = ((double, double)[])_xf.Quad.Clone();
        var km = _lastMods; _xfShift = (km & KeyModifiers.Shift) != 0; _xfAlt = (km & KeyModifiers.Alt) != 0;
    }

    private KeyModifiers _lastMods;
    private bool _modsHooked;
    private void HookMods()
    {
        if (_modsHooked) return; _modsHooked = true;
        AddHandler(PointerPressedEvent, (object? _, PointerPressedEventArgs a) => _lastMods = a.KeyModifiers, RoutingStrategies.Tunnel, true);
        AddHandler(PointerMovedEvent, (object? _, PointerEventArgs a) => _lastMods = a.KeyModifiers, RoutingStrategies.Tunnel, true);
    }

    private void XfMove(double x, double y)
    {
        if (_xf is null || _xfMode == XfMode.None) return;
        _xfShift = (_lastMods & KeyModifiers.Shift) != 0; _xfAlt = (_lastMods & KeyModifiers.Alt) != 0;
        if (_xf.Quad is not null && _qStart is not null && _xfMode != XfMode.None)
        {
            var q = _xf.Quad; double mx = x - _grabX, my = y - _grabY;
            if (_xfMode == XfMode.Move) for (var i = 0; i < 4; i++) q[i] = (_qStart[i].x + mx, _qStart[i].y + my);
            else if (_qj == 0)
            {
                var i = _qi; q[i] = (_qStart[i].x + mx, _qStart[i].y + my);
                if (_xfKind == 2) { var n = i switch { 0 => 1, 1 => 0, 2 => 3, _ => 2 }; q[n] = (_qStart[n].x - mx, _qStart[n].y + my); }
            }
            else
            {
                var a = _qi; var b = (_qi + 1) % 4; bool horiz = a % 2 == 0; // lati alto/basso scorrono in orizzontale, sinistro/destro in verticale
                if (horiz) { q[a] = (_qStart[a].x + mx, _qStart[a].y); q[b] = (_qStart[b].x + mx, _qStart[b].y); } else { q[a] = (_qStart[a].x, _qStart[a].y + my); q[b] = (_qStart[b].x, _qStart[b].y + my); }
            }
            _xf.Preview(); Canvas.InvalidateVisual(); return;
        }
        switch (_xfMode)
        {
            case XfMode.Move: _xf.Cx = _startCx + (x - _grabX); _xf.Cy = _startCy + (y - _grabY); break;
            case XfMode.Rotate:
            {
                var a = Math.Atan2(y - _xf.Cy, x - _xf.Cx); var rot = _xfStartRot + (a - _xfStartAng);
                if (_xfShift) rot = Math.Round(rot / (Math.PI / 12)) * (Math.PI / 12);
                _xf.Rot = rot; break;
            }
            case XfMode.Scale:
            {
                var (lx, ly) = ToLocal(x, y); double W = _xf.Hw * _xf.Sx, H = _xf.Hh * _xf.Sy; double nW = W, nH = H;
                if (_hx != 0) nW = _xfAlt ? _hx * lx : _hx * (lx + _hx * W) / 2;
                if (_hy != 0) nH = _xfAlt ? _hy * ly : _hy * (ly + _hy * H) / 2;
                if (_xfShift && _hx != 0 && _hy != 0)
                {
                    var r = Math.Max(Math.Abs(nW / W), Math.Abs(nH / H)); nW = W * r * Math.Sign(nW / W == 0 ? 1 : nW / W); nH = H * r * Math.Sign(nH / H == 0 ? 1 : nH / H);
                }
                else if (_xfShift && (_hx != 0) != (_hy != 0)) { var r = _hx != 0 ? nW / W : nH / H; nW = W * r; nH = H * r; }
                double shx = _xfAlt ? 0 : _hx * (nW - W), shy = _xfAlt ? 0 : _hy * (nH - H);
                if (_hx == 0 && !(_xfShift)) shx = 0; if (_hy == 0 && !(_xfShift)) shy = 0;
                double cs = Math.Cos(_xf.Rot), sn = Math.Sin(_xf.Rot);
                _xf.Sx = nW / _xf.Hw; _xf.Sy = nH / _xf.Hh;
                if (Math.Abs(_xf.Sx) < 0.01) _xf.Sx = 0.01 * (_xf.Sx < 0 ? -1 : 1); if (Math.Abs(_xf.Sy) < 0.01) _xf.Sy = 0.01 * (_xf.Sy < 0 ? -1 : 1);
                _xf.Cx += shx * cs - shy * sn; _xf.Cy += shx * sn + shy * cs;
                break;
            }
        }
        _xf.Preview(); Canvas.InvalidateVisual();
    }

    private void XfUp(double x, double y) { _xfMode = XfMode.None; }

    private void XfOverlay(DrawingContext ctx, Func<Point, Point> toScreen)
    {
        _oOverlay?.Invoke(ctx, toScreen);
        if (_xf is null) return;
        var c = _xf.Corners().Select(p => toScreen(new Point(p.x, p.y))).ToArray();
        for (var i = 0; i < 4; i++) ctx.DrawLine(XfPen, c[i], c[(i + 1) % 4]);
        (int, int)[] hs = [(-1, -1), (1, -1), (1, 1), (-1, 1), (0, -1), (1, 0), (0, 1), (-1, 0)];
        if (_xf.Quad is not null) { foreach (var q in _xf.Quad) { var p = toScreen(new Point(q.x, q.y)); ctx.DrawRectangle(Brushes.White, XfPen, new Rect(p.X - 4, p.Y - 4, 8, 8)); } return; }
        foreach (var (hx, hy) in hs) { var p = toScreen(HandlePoint(hx, hy)); ctx.DrawRectangle(Brushes.White, XfPen, new Rect(p.X - 4, p.Y - 4, 8, 8)); }
        var ctr = toScreen(new Point(_xf.Cx, _xf.Cy)); ctx.DrawLine(XfPen, new Point(ctr.X - 5, ctr.Y), new Point(ctr.X + 5, ctr.Y)); ctx.DrawLine(XfPen, new Point(ctr.X, ctr.Y - 5), new Point(ctr.X, ctr.Y + 5));
    }
}
