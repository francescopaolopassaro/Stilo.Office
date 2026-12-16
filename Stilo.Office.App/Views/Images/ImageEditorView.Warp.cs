using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Deformazione a griglia: si trascinano i punti della griglia sul livello attivo, con anteprima dal vivo (Invio applica, Esc annulla).</summary>
public sealed partial class ImageEditorView
{
    private bool _warpActive, _warpApplied;
    private WarpGrid _warpGrid = new(4, 4);
    private int _warpIdx, _warpDrag = -1;
    private Border? _warpBar;

    private void ActivateWarp()
    {
        if (_doc.Active.IsGroup || _doc.Active.IsAdjustment || _doc.Active.LockAll) { StatusText.Text = Loc.T("img.warp.nolayer"); return; }
        SelectTool(ToolKind.Picker); _warpActive = true; _warpIdx = _doc.ActiveIndex; _warpGrid = new WarpGrid(4, 4); _warpApplied = false; _warpDrag = -1;
        EnsureWarpBar(); _warpBar!.IsVisible = true; RefreshOptionsBar();
        foreach (var b in ToolButtons()) b.Classes.Set("active", b.Tag as string == "Warp");
        Canvas.Cursor = new Cursor(StandardCursorType.Arrow);
        Canvas.DragDown = WarpDown; Canvas.DragMove = WarpMove; Canvas.DragUp = WarpUp; Canvas.HoverMove = (x, y) => Canvas.Cursor = new Cursor(WarpHit(x, y) >= 0 ? StandardCursorType.Hand : StandardCursorType.Arrow);
        Canvas.Overlay = WarpOverlay; Canvas.InvalidateVisual();
    }

    private void WarpOff() { if (!_warpActive) return; _warpActive = false; _warpDrag = -1; if (_warpBar is not null) _warpBar.IsVisible = false; }

    private void EnsureWarpBar()
    {
        if (_warpBar is not null) return;
        Button B(string key, Action act, bool primary = false) { var b = new Button { Content = Loc.T(key) }; b.Classes.Add("dlg"); if (primary) b.Classes.Add("primary"); b.Click += (_, _) => act(); return b; }
        var dens = new ComboBox { Width = 90, ItemsSource = new[] { "3 × 3", "4 × 4", "6 × 6", "8 × 8" }, SelectedIndex = 1 };
        dens.SelectionChanged += (_, _) =>
        {
            if (!_warpActive) return; RevertWarp();
            var n = dens.SelectedIndex switch { 0 => 3, 2 => 6, 3 => 8, _ => 4 }; _warpGrid = new WarpGrid(n, n); Canvas.InvalidateVisual();
        };
        var hint = new TextBlock { Text = Loc.T("img.warp.hint"), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 280, TextWrapping = TextWrapping.Wrap }; hint.Classes.Add("hint");
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(new TextBlock { Text = Loc.T("img.warp.grid"), VerticalAlignment = VerticalAlignment.Center }); sp.Children.Add(dens);
        sp.Children.Add(B("img.persp.apply", ApplyWarp, true)); sp.Children.Add(B("img.persp.cancel", CancelWarp)); sp.Children.Add(B("img.persp.reset", () => { RevertWarp(); _warpGrid.Reset(); Canvas.InvalidateVisual(); })); sp.Children.Add(hint);
        _warpBar = new Border { Child = sp, IsVisible = false }; _warpBar.Classes.Add("group"); OptionsPanel.Children.Add(_warpBar);
    }

    private void RevertWarp() { if (_warpApplied) { _doc.Undo(); _warpApplied = false; } }

    private void ApplyWarp()
    {
        if (!_warpActive) return;
        if (!_warpApplied && !_warpGrid.IsIdentity && _warpIdx < _doc.Layers.Count) _doc.WarpLayer(_doc.Layers[_warpIdx], _warpGrid);
        WarpOff(); SelectTool(ToolKind.Picker);
    }

    private void CancelWarp() { if (!_warpActive) return; RevertWarp(); WarpOff(); SelectTool(ToolKind.Picker); }

    private bool WarpKey(Key key)
    {
        if (!_warpActive) return false;
        if (key == Key.Enter) { ApplyWarp(); return true; }
        if (key == Key.Escape) { CancelWarp(); return true; }
        return false;
    }

    private (double x, double y) WarpPoint(int c, int r)
    {
        var o = _warpGrid.At(c, r); return ((double)c / _warpGrid.Cols * _doc.Width + o.dx, (double)r / _warpGrid.Rows * _doc.Height + o.dy);
    }

    private int WarpHit(double x, double y)
    {
        var tol = 14 * Px; var best = -1; var bd = double.MaxValue;
        for (var r = 0; r <= _warpGrid.Rows; r++) for (var c = 0; c <= _warpGrid.Cols; c++)
        { var p = WarpPoint(c, r); var d = Math.Sqrt((x - p.x) * (x - p.x) + (y - p.y) * (y - p.y)); if (d <= tol && d < bd) { bd = d; best = r * (_warpGrid.Cols + 1) + c; } }
        return best;
    }

    private void WarpDown(double x, double y) { _warpDrag = WarpHit(x, y); Canvas.InvalidateVisual(); }

    private void WarpMove(double x, double y)
    {
        if (_warpDrag < 0) return;
        int c = _warpDrag % (_warpGrid.Cols + 1), r = _warpDrag / (_warpGrid.Cols + 1);
        _warpGrid.Offsets[_warpDrag] = (x - (double)c / _warpGrid.Cols * _doc.Width, y - (double)r / _warpGrid.Rows * _doc.Height);
        if ((long)_doc.Width * _doc.Height <= 6_000_000 && _warpIdx < _doc.Layers.Count)
        {
            RevertWarp(); _warpApplied = _doc.WarpLayer(_doc.Layers[_warpIdx], _warpGrid);
        }
        Canvas.InvalidateVisual();
    }

    private void WarpUp(double x, double y) { _warpDrag = -1; Canvas.InvalidateVisual(); }

    private void WarpOverlay(DrawingContext ctx, Func<Point, Point> toScreen)
    {
        var line = new Pen(new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), 1.4); var halo = new Pen(new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)), 3.2);
        var cols = _warpGrid.Cols; var rows = _warpGrid.Rows; const int N = 28;
        Point P(double u, double v) { var o = _warpGrid.Sample(u, v); return toScreen(new Point(u * _doc.Width + o.dx, v * _doc.Height + o.dy)); }
        for (var pass = 0; pass < 2; pass++)
        {
            var pen = pass == 0 ? halo : line;
            for (var r = 0; r <= rows; r++) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(P(0, (double)r / rows), false); for (var i = 1; i <= N; i++) c.LineTo(P((double)i / N, (double)r / rows)); c.EndFigure(false); } ctx.DrawGeometry(null, pen, g); }
            for (var k = 0; k <= cols; k++) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(P((double)k / cols, 0), false); for (var i = 1; i <= N; i++) c.LineTo(P((double)k / cols, (double)i / N)); c.EndFigure(false); } ctx.DrawGeometry(null, pen, g); }
        }
        for (var r = 0; r <= rows; r++) for (var c = 0; c <= cols; c++)
        { var p = WarpPoint(c, r); var active = r * (cols + 1) + c == _warpDrag; var moved = Math.Abs(_warpGrid.At(c, r).dx) + Math.Abs(_warpGrid.At(c, r).dy) > 0.01; DrawHandle(ctx, toScreen(new Point(p.x, p.y)), moved || active ? 6 : 4.5, active); }
    }
}
