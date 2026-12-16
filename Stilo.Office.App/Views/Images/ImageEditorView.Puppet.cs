using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Marionetta: clic per mettere una puntina, trascina una puntina per deformare l'immagine attorno; Alt+clic o Canc la toglie.</summary>
public sealed partial class ImageEditorView
{
    private sealed class Pin { public double X, Y, ToX, ToY; }
    private bool _pupActive, _pupApplied;
    private readonly List<Pin> _pins = [];
    private Pin? _pupDrag, _pupSel;
    private int _pupIdx;
    private Border? _pupBar;

    private void ActivatePuppet()
    {
        if (_doc.Active.IsGroup || _doc.Active.IsAdjustment || _doc.Active.LockAll) { StatusText.Text = Loc.T("img.warp.nolayer"); return; }
        SelectTool(ToolKind.Picker); _pupActive = true; _pupIdx = _doc.ActiveIndex; _pins.Clear(); _pupApplied = false; _pupDrag = _pupSel = null;
        EnsurePupBar(); _pupBar!.IsVisible = true; RefreshOptionsBar();
        foreach (var b in ToolButtons()) b.Classes.Set("active", b.Tag as string == "Puppet");
        Canvas.Cursor = new Cursor(StandardCursorType.Cross);
        Canvas.DragDown = PupDown; Canvas.DragMove = PupMove; Canvas.DragUp = (_, _) => { _pupDrag = null; Canvas.InvalidateVisual(); };
        Canvas.HoverMove = (x, y) => Canvas.Cursor = new Cursor(PupHit(x, y) is not null ? StandardCursorType.Hand : StandardCursorType.Cross);
        Canvas.Overlay = PupOverlay; Canvas.InvalidateVisual();
    }

    private void PupOff() { if (!_pupActive) return; _pupActive = false; _pupDrag = null; if (_pupBar is not null) _pupBar.IsVisible = false; }

    private void EnsurePupBar()
    {
        if (_pupBar is not null) return;
        Button B(string key, Action act, bool primary = false) { var b = new Button { Content = Loc.T(key) }; b.Classes.Add("dlg"); if (primary) b.Classes.Add("primary"); b.Click += (_, _) => act(); return b; }
        var hint = new TextBlock { Text = Loc.T("img.puppet.hint"), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 340, TextWrapping = TextWrapping.Wrap }; hint.Classes.Add("hint");
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(B("img.persp.apply", ApplyPuppet, true)); sp.Children.Add(B("img.persp.cancel", CancelPuppet)); sp.Children.Add(B("img.persp.reset", () => { RevertPuppet(); _pins.Clear(); _pupSel = null; Canvas.InvalidateVisual(); })); sp.Children.Add(hint);
        _pupBar = new Border { Child = sp, IsVisible = false }; _pupBar.Classes.Add("group"); OptionsPanel.Children.Add(_pupBar);
    }

    private void RevertPuppet() { if (_pupApplied) { _doc.Undo(); _pupApplied = false; } }

    private IReadOnlyList<PuppetPin> PinList() => _pins.Select(p => new PuppetPin(p.X, p.Y, p.ToX, p.ToY)).ToList();

    private void ApplyPuppet()
    {
        if (!_pupActive) return;
        if (!_pupApplied && _pins.Count > 0 && _pupIdx < _doc.Layers.Count) _doc.PuppetWarp(_doc.Layers[_pupIdx], PinList());
        PupOff(); SelectTool(ToolKind.Picker);
    }

    private void CancelPuppet() { if (!_pupActive) return; RevertPuppet(); PupOff(); SelectTool(ToolKind.Picker); }

    private bool PupKey(Key key)
    {
        if (!_pupActive) return false;
        if (key == Key.Enter) { ApplyPuppet(); return true; }
        if (key == Key.Escape) { CancelPuppet(); return true; }
        if ((key == Key.Delete || key == Key.Back) && _pupSel is { } s) { _pins.Remove(s); _pupSel = null; PupPreview(); return true; }
        return false;
    }

    private Pin? PupHit(double x, double y)
    {
        var tol = 12 * Px; Pin? best = null; var bd = double.MaxValue;
        foreach (var p in _pins) { var d = Math.Sqrt((x - p.ToX) * (x - p.ToX) + (y - p.ToY) * (y - p.ToY)); if (d <= tol && d < bd) { bd = d; best = p; } }
        return best;
    }

    private void PupPreview()
    {
        if ((long)_doc.Width * _doc.Height <= 6_000_000 && _pupIdx < _doc.Layers.Count) { RevertPuppet(); _pupApplied = _pins.Count > 0 && _doc.PuppetWarp(_doc.Layers[_pupIdx], PinList()); }
        Canvas.InvalidateVisual();
    }

    private void PupDown(double x, double y)
    {
        var hit = PupHit(x, y);
        if (hit is not null && (_lastMods & KeyModifiers.Alt) != 0) { _pins.Remove(hit); _pupSel = null; PupPreview(); return; }
        if (hit is null) { hit = new Pin { X = x, Y = y, ToX = x, ToY = y }; _pins.Add(hit); }
        _pupSel = hit; _pupDrag = hit; Canvas.InvalidateVisual();
    }

    private void PupMove(double x, double y)
    {
        if (_pupDrag is not { } p) return; p.ToX = x; p.ToY = y; PupPreview();
    }

    private void PupOverlay(DrawingContext ctx, Func<Point, Point> toScreen)
    {
        var halo = new Pen(new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), 4); var dash = new Pen(Brushes.White, 1.6, new DashStyle([3, 3], 0));
        foreach (var p in _pins)
        {
            var a = toScreen(new Point(p.X, p.Y)); var b = toScreen(new Point(p.ToX, p.ToY));
            if (Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) > 3) { ctx.DrawLine(halo, a, b); ctx.DrawLine(dash, a, b); ctx.DrawEllipse(Brushes.White, new Pen(new SolidColorBrush(Color.Parse("#9C7434")), 1.5), a, 3, 3); }
            DrawHandle(ctx, b, 7, p == _pupSel);
        }
    }
}
