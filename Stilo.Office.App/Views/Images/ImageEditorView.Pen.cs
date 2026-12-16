using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Penna e tracciati: clic = punto d'angolo, clic+trascina = punto con maniglie, clic sul primo punto chiude. Alt+clic su un punto: liscio/angolo.</summary>
public sealed partial class ImageEditorView
{
    private enum PenDrag { None, NewAnchor, Anchor, In, Out, Free }
    private CheckBox? _penFree;
    private readonly List<(double x, double y)> _penFreePts = [];
    private bool _penActive;
    private VectorPath? _penPath;
    private SubPath? _penSub;
    private Anchor? _penSel;
    private PenDrag _penDrag;
    private Point? _penHover;
    private Border? _penBar;
    private ComboBox? _penCombo;
    private bool _penBusy;
    private PathsPanel? _pathsPanel;
    private static readonly IPen PenLine = new Pen(new SolidColorBrush(Color.Parse("#9C7434")), 1.6);
    private static readonly IPen PenHandle = new Pen(new SolidColorBrush(Color.Parse("#7A6A4A")), 1);
    private static readonly IPen PenGhost = new Pen(new SolidColorBrush(Color.Parse("#9C7434")), 1, new DashStyle([4, 4], 0));

    private void ActivatePen(VectorPath? use = null)
    {
        SelectTool(ToolKind.Picker);
        _penActive = true;
        if (use is not null) { _penPath = use; _penSub = use.Subpaths.LastOrDefault(s => !s.Closed); }
        else if (_penPath is null || !_doc.Paths.Contains(_penPath)) { _penPath = _doc.Paths.LastOrDefault(); _penSub = _penPath?.Subpaths.LastOrDefault(s => !s.Closed); }
        EnsurePenBar(); _penBar!.IsVisible = true; RefreshPenCombo(); RefreshOptionsBar();
        foreach (var b in ToolButtons()) b.Classes.Set("active", b.Tag as string == "Pen");
        Canvas.Cursor = new Cursor(StandardCursorType.Cross);
        Canvas.DragDown = PenDown; Canvas.DragMove = PenMove; Canvas.DragUp = PenUp;
        Canvas.HoverMove = (x, y) => { if (_penSub is { Closed: false, Anchors.Count: > 0 }) { _penHover = new Point(x, y); Canvas.InvalidateVisual(); } };
        Canvas.Overlay = PenOverlay; Canvas.InvalidateVisual();
    }

    private void PenOff()
    {
        if (!_penActive) return;
        _penActive = false; _penDrag = PenDrag.None; _penHover = null; if (_penBar is not null) _penBar.IsVisible = false;
    }

    private void EnsurePenBar()
    {
        if (_penBar is not null) return;
        Button B(string key, Action act, bool primary = false) { var b = new Button { Content = Loc.T(key) }; b.Classes.Add("dlg"); if (primary) b.Classes.Add("primary"); b.Click += (_, _) => act(); return b; }
        _penCombo = new ComboBox { MinWidth = 130 };
        _penCombo.SelectionChanged += (_, _) =>
        {
            if (_penBusy || _penCombo.SelectedIndex < 0 || _penCombo.SelectedIndex >= _doc.Paths.Count) return;
            _penPath = _doc.Paths[_penCombo.SelectedIndex]; _penSub = _penPath.Subpaths.LastOrDefault(s => !s.Closed); _penSel = null; Canvas.InvalidateVisual();
        };
        var sp = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6 };
        sp.Children.Add(_penCombo);
        _penFree = new CheckBox { Content = Loc.T("img.path.freehand"), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center }; sp.Children.Add(_penFree);
        sp.Children.Add(B("img.path.new", () => { _penPath = null; _penSub = null; _penSel = null; NewPenPath(); RefreshPenCombo(); Canvas.InvalidateVisual(); }));
        sp.Children.Add(B("img.path.fill", () => { if (_penPath is { IsEmpty: false }) { var c = _tools.Color; _doc.FillPath(_penPath, c.r, c.g, c.b, OpacityOpt.Value / 100); } }));
        sp.Children.Add(B("img.path.stroke", () => { if (_penPath is { IsEmpty: false }) { var c = _tools.Color; _doc.StrokePath(_penPath, _tools.Size, c.r, c.g, c.b, OpacityOpt.Value / 100); } }));
        sp.Children.Add(B("img.path.select", () => { if (_penPath is { IsEmpty: false }) _doc.PathToSelection(_penPath); }));
        sp.Children.Add(B("img.path.delete", () => { if (_penPath is not null) { _doc.Checkpoint("path.edit"); _doc.Paths.Remove(_penPath); _penPath = _doc.Paths.LastOrDefault(); _penSub = null; _penSel = null; RefreshPenCombo(); Canvas.InvalidateVisual(); } }));
        var hint = new TextBlock { Text = Loc.T("img.path.hint"), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, MaxWidth = 360, TextWrapping = TextWrapping.Wrap }; hint.Classes.Add("hint");
        sp.Children.Add(hint);
        _penBar = new Border { Child = sp, IsVisible = false }; _penBar.Classes.Add("group");
        OptionsPanel.Children.Add(_penBar);
    }

    private void RefreshPenCombo()
    {
        if (_penCombo is null) return;
        _penBusy = true; _penCombo.ItemsSource = _doc.Paths.Select(p => p.Name).ToList();
        _penCombo.SelectedIndex = _penPath is null ? -1 : _doc.Paths.IndexOf(_penPath); _penBusy = false;
        _pathsPanel?.Refresh(_penPath);
    }

    private void NewPenPath()
    {
        _doc.Checkpoint("path.edit");
        _penPath = new VectorPath { Name = Loc.T("img.path.name") + " " + (_doc.Paths.Count + 1) };
        _penSub = new SubPath(); _penPath.Subpaths.Add(_penSub); _doc.Paths.Add(_penPath); RefreshPenCombo();
    }

    /// <summary>Dopo Annulla/Ripeti gli oggetti del tracciato sono nuovi: riallinea la selezione corrente.</summary>
    private void PenSync()
    {
        if (_penPath is not null && !_doc.Paths.Contains(_penPath)) { _penPath = _doc.Paths.LastOrDefault(); _penSub = _penPath?.Subpaths.LastOrDefault(s => !s.Closed); _penSel = null; RefreshPenCombo(); }
    }

    private double PenTol => 8 * Px;

    private bool Near(double x, double y, double px, double py) => Math.Abs(x - px) <= PenTol && Math.Abs(y - py) <= PenTol;

    private void PenDown(double x, double y)
    {
        PenSync(); _doc.Checkpoint("path.edit");
        var alt = (_lastMods & KeyModifiers.Alt) != 0;
        if ((_lastMods & KeyModifiers.Control) != 0 && _penPath is not null && _doc.AddPointOnPath(_penPath, x, y, PenTol) is { } added) { _penSel = added; Canvas.InvalidateVisual(); return; }
        if (_penPath is null) NewPenPath();
        if (_penFree?.IsChecked == true) { _penFreePts.Clear(); _penFreePts.Add((x, y)); _penDrag = PenDrag.Free; Canvas.InvalidateVisual(); return; }
        // maniglie dell'ancora selezionata
        if (_penSel is { } sel)
        {
            if (sel.In is { } i && Near(x, y, i.x, i.y)) { _penDrag = PenDrag.In; return; }
            if (sel.Out is { } o && Near(x, y, o.x, o.y)) { _penDrag = PenDrag.Out; return; }
        }
        // ancore esistenti (di tutti i sottotracciati del tracciato)
        foreach (var s in _penPath!.Subpaths)
            for (var k = 0; k < s.Anchors.Count; k++)
            {
                var a = s.Anchors[k]; if (!Near(x, y, a.X, a.Y)) continue;
                if (s == _penSub && k == 0 && !s.Closed && s.Anchors.Count >= 2) { s.Closed = true; _penSel = a; _penSub = null; Canvas.InvalidateVisual(); return; }
                if (alt) { if (a.IsSmooth) { a.In = a.Out = null; } else { a.In = (a.X - 20 * Px, a.Y); a.Out = (a.X + 20 * Px, a.Y); } _penSel = a; Canvas.InvalidateVisual(); return; }
                _penSel = a; _penDrag = PenDrag.Anchor; Canvas.InvalidateVisual(); return;
            }
        // nuovo punto
        if (_penSub is null || _penSub.Closed) { _penSub = new SubPath(); _penPath.Subpaths.Add(_penSub); }
        var na = new Anchor { X = x, Y = y }; _penSub.Anchors.Add(na); _penSel = na; _penDrag = PenDrag.NewAnchor; RefreshPenCombo(); Canvas.InvalidateVisual();
    }

    private void PenMove(double x, double y)
    {
        if (_penDrag == PenDrag.Free) { var l = _penFreePts[^1]; if (Math.Abs(x - l.x) + Math.Abs(y - l.y) >= 1.5 * Px) _penFreePts.Add((x, y)); Canvas.InvalidateVisual(); return; }
        if (_penSel is not { } a || _penDrag == PenDrag.None) return;
        var alt = (_lastMods & KeyModifiers.Alt) != 0;
        switch (_penDrag)
        {
            case PenDrag.Anchor:
            {
                double dx = x - a.X, dy = y - a.Y; a.X = x; a.Y = y;
                if (a.In is { } i) a.In = (i.x + dx, i.y + dy); if (a.Out is { } o) a.Out = (o.x + dx, o.y + dy); break;
            }
            case PenDrag.NewAnchor: a.Out = (x, y); a.In = (2 * a.X - x, 2 * a.Y - y); break;
            case PenDrag.Out: a.Out = (x, y); if (!alt && a.In is not null) a.In = (2 * a.X - x, 2 * a.Y - y); break;
            case PenDrag.In: a.In = (x, y); if (!alt && a.Out is not null) a.Out = (2 * a.X - x, 2 * a.Y - y); break;
        }
        Canvas.InvalidateVisual();
    }

    private void PenUp(double x, double y)
    {
        if (_penDrag == PenDrag.Free)
        {
            _penDrag = PenDrag.None;
            if (_penFreePts.Count >= 3)
            {
                var sub = CurveFit.FitPolyline(_penFreePts, false, Math.Max(1.5, 2.5 * Px), 60);
                if (sub.Anchors.Count > 1) { if (_penPath is null) NewPenPath(); _penPath!.Subpaths.Add(sub); _penSub = null; RefreshPenCombo(); }
            }
            _penFreePts.Clear(); Canvas.InvalidateVisual(); return;
        }
        if (_penDrag == PenDrag.NewAnchor && _penSel is { } a && a.Out is { } o && Math.Abs(o.x - a.X) + Math.Abs(o.y - a.Y) < 3 * Px) { a.In = a.Out = null; }
        _penDrag = PenDrag.None; Canvas.InvalidateVisual();
    }

    private bool PenKey(Key key)
    {
        if (!_penActive) return false;
        if (key == Key.Enter || key == Key.Escape) { _penSub = null; _penSel = null; _penHover = null; Canvas.InvalidateVisual(); return true; }
        if ((key == Key.Delete || key == Key.Back) && _penSel is { } a && _penPath is not null)
        {
            _doc.Checkpoint("path.edit");
            foreach (var s in _penPath.Subpaths.ToList()) { if (s.Anchors.Remove(a)) { if (s.Anchors.Count == 0) _penPath.Subpaths.Remove(s); if (_penSub == s && s.Anchors.Count == 0) _penSub = null; } }
            _penSel = null; Canvas.InvalidateVisual(); return true;
        }
        return false;
    }

    private void PenOverlay(DrawingContext ctx, Func<Point, Point> toScreen)
    {
        PenSync();
        if (_penFreePts.Count > 1) { var fg = new StreamGeometry(); using (var c = fg.Open()) { c.BeginFigure(toScreen(new Point(_penFreePts[0].x, _penFreePts[0].y)), false); for (var i = 1; i < _penFreePts.Count; i++) c.LineTo(toScreen(new Point(_penFreePts[i].x, _penFreePts[i].y))); c.EndFigure(false); } ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#9C7434")), 2), fg); }
        if (_penPath is null) return;
        Point S(double x, double y) => toScreen(new Point(x, y));
        foreach (var (pts, closed) in _penPath.Flatten())
        {
            if (pts.Count < 2) continue;
            var g = new StreamGeometry();
            using (var c = g.Open()) { c.BeginFigure(S(pts[0].x, pts[0].y), false); for (var i = 1; i < pts.Count; i++) c.LineTo(S(pts[i].x, pts[i].y)); if (closed) c.EndFigure(true); else c.EndFigure(false); }
            ctx.DrawGeometry(null, PenLine, g);
        }
        if (_penSub is { Closed: false, Anchors.Count: > 0 } open && _penHover is { } h)
        {
            var l = open.Anchors[^1]; ctx.DrawLine(PenGhost, S(l.X, l.Y), toScreen(h));
        }
        foreach (var s in _penPath.Subpaths)
            foreach (var a in s.Anchors)
            {
                var p = S(a.X, a.Y); var selected = a == _penSel;
                if (selected)
                {
                    if (a.In is { } i) { var q = S(i.x, i.y); ctx.DrawLine(PenHandle, p, q); ctx.DrawEllipse(Brushes.White, PenHandle, q, 3.5, 3.5); }
                    if (a.Out is { } o) { var q = S(o.x, o.y); ctx.DrawLine(PenHandle, p, q); ctx.DrawEllipse(Brushes.White, PenHandle, q, 3.5, 3.5); }
                }
                ctx.DrawRectangle(selected ? PenLine.Brush : Brushes.White, PenLine, new Rect(p.X - 4, p.Y - 4, 8, 8));
            }
    }
}

public sealed partial class ImageEditorView
{
    /// <summary>Attiva lo strumento associato a una scorciatoia (vedi <see cref="ImagePrefs.ToolDefaults"/>).</summary>
    private void RunToolShortcut(string id)
    {
        switch (id)
        {
            case "brush": SelectTool(ToolKind.Brush); break;
            case "pencil": SelectTool(ToolKind.Pencil); break;
            case "eraser": SelectTool(ToolKind.Eraser); break;
            case "clone": SelectTool(ToolKind.Clone); break;
            case "pen": ActivatePen(); break;
            case "heal": SelectTool(ToolKind.Heal); break;
            case "smudge": SelectTool(ToolKind.Smudge); break;
            case "fill": SelectTool(ToolKind.Fill); break;
            case "picker": SelectTool(ToolKind.Picker); break;
            case "line": SelectTool(ToolKind.Line); break;
            case "rect": ActivateShape(ShapeKind.Rectangle); break;
            case "ellipse": ActivateShape(ShapeKind.Ellipse); break;
            case "shape": ActivateShape(); break;
            case "pan": SelectTool(ToolKind.Pan); break;
            case "text": ActivateText(); break;
            case "move": SelectTool(ToolKind.Move); break;
            case "crop": SelectTool(ToolKind.Crop); break;
            case "wand": SelectTool(ToolKind.MagicWand); break;
            case "select": ActivateSelect(); break;
            case "lasso": ActivateSelect(SelKind.Lasso); break;
            case "polygon": ActivateSelect(SelKind.Polygon); break;
            case "gradient": ActivateGradient(); break;
            case "persp": ActivatePersp(); break;
            case "warp": ActivateWarp(); break;
            case "puppet": ActivatePuppet(); break;
        }
    }
}

public sealed partial class ImageEditorView
{
    private async Task PrefsThenApplyAsync(Window owner)
    {
        if (await ExtraDialogs.PreferencesAsync(owner)) ApplyPrefsToView();
    }

    /// <summary>Applica le preferenze alla vista (righelli, griglia, unità, aggancio).</summary>
    private void ApplyPrefsToView()
    {
        var p = ImagePrefs.Current;
        Canvas.RulerUnit = p.RulerUnit; Canvas.GridSize = p.GridSize; Canvas.ShowRulers = p.ShowRulers; Canvas.ShowGrid = p.ShowGrid; Canvas.SnapToGuides = p.SnapToGuides;
        Canvas.InvalidateVisual();
    }
}
