using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

// Strumenti «Forma» e «Testo»: opzioni nella barra, rasterizzazione su un nuovo livello.
public sealed partial class ImageEditorView
{
    private bool _optsReady;
    private Point? _shapeStart, _shapeNow;

    /// <summary>Riempie i selettori di font/dimensione del testo e collega le opzioni delle forme.</summary>
    private void InitShapeAndTextOptions()
    {
        _optsReady = true;
        ShapeKindBox.SelectionChanged += (_, _) => { UpdateShapeOptionVisibility(); RefreshShapeGalleryButton(); };
        BuildShapeGallery();
        ShapeKindBox.SelectionChanged += (_, _) => UpdateShapeOptionVisibility();
    }

    private static Avalonia.Controls.Shapes.Path ShapeIcon(ShapeKind k, double w = 28, double h = 20)
    {
        var spec = new ShapeSpec(k, false, (0, 0, 0), true, (0, 0, 0), 1.4, BorderStyle.Solid, 4, 5, 1);
        return new Avalonia.Controls.Shapes.Path
        {
            Data = ShapeKit.Build(spec, new Rect(2, 2, w - 4, h - 4)), Width = w, Height = h,
            Stroke = new SolidColorBrush(Color.Parse("#1F2430")), StrokeThickness = 1.5, StrokeJoin = PenLineJoin.Round, Fill = Brushes.Transparent,
        };
    }

    private void RefreshShapeGalleryButton() => ShapeGalleryBtn.Content = new StackPanel
    {
        Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8,
        Children = { ShapeIcon(CurrentShapeKind), new TextBlock { Text = ((ComboBoxItem)ShapeKindBox.Items[Math.Max(0, ShapeKindBox.SelectedIndex)]!).Content?.ToString(), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, FontSize = 12.5 } },
    };

    /// <summary>Galleria delle forme come in Paint: una griglia di icone in un menu a comparsa.</summary>
    private void BuildShapeGallery()
    {
        var wrap = new WrapPanel { Width = 6 * 46 };
        var fly = new Flyout { Content = wrap, Placement = Avalonia.Controls.PlacementMode.BottomEdgeAlignedLeft };
        for (var i = 0; i < ShapeKindBox.Items.Count; i++)
        {
            var idx = i; var kind = (ShapeKind)i;
            var b = new Button { Content = ShapeIcon(kind, 32, 24), Width = 42, Height = 36, Margin = new Thickness(2), Padding = new Thickness(0), HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center, Background = Brushes.Transparent };
            ToolTip.SetTip(b, ((ComboBoxItem)ShapeKindBox.Items[i]!).Content?.ToString());
            b.Click += (_, _) => { ShapeKindBox.SelectedIndex = idx; fly.Hide(); };
            wrap.Children.Add(b);
        }
        ShapeGalleryBtn.Flyout = fly;
        RefreshShapeGalleryButton();
    }

    private ShapeKind CurrentShapeKind => (ShapeKind)Math.Max(0, ShapeKindBox.SelectedIndex);

    private void UpdateShapeOptionVisibility()
    {
        CornerOpt.IsVisible = CurrentShapeKind == ShapeKind.Rounded;
        PointsOpt.IsVisible = CurrentShapeKind == ShapeKind.Star;
        ShapeFillOpt.IsVisible = CurrentShapeKind != ShapeKind.Line;
    }

    private void ActivateShape(ShapeKind? kind = null)
    {
        SelectTool(ToolKind.Picker);
        if (!_optsReady) InitShapeAndTextOptions();
        if (kind is { } k) ShapeKindBox.SelectedIndex = (int)k;
        UpdateShapeOptionVisibility();
        ShapeOpts.IsVisible = true;
        RefreshOptionsBar();
        OpacityOpt.IsVisible = true;
        ShapeBtn.Classes.Set("active", true);
        foreach (var b in ToolButtons().Where(b => b != ShapeBtn)) b.Classes.Set("active", false);
        Canvas.Cursor = new Cursor(StandardCursorType.Cross);
        Canvas.DragDown = (x, y) => { _shapeStart = new Point(x, y); _shapeNow = _shapeStart; Canvas.InvalidateVisual(); };
        Canvas.DragMove = (x, y) => { if (_shapeStart is null) return; _shapeNow = new Point(x, y); Canvas.InvalidateVisual(); };
        Canvas.DragUp = (x, y) =>
        {
            if (_shapeStart is not { } s) return;
            var e = new Point(x, y);
            _shapeStart = _shapeNow = null;
            Canvas.InvalidateVisual();
            CommitShape(s, e);
        };
        Canvas.Overlay = (ctx, toScreen) =>
        {
            if (_shapeStart is not { } a || _shapeNow is not { } b) return;
            var r = ShapeRect(a, b, Keyboard());
            var spec = CurrentShapeSpec();
            var tl = toScreen(r.TopLeft); var br = toScreen(r.BottomRight);
            var screen = new Rect(tl, br);
            var pen = ShapeKit.MakePen(spec, Canvas.Zoom) ?? (spec.Kind == ShapeKind.Line ? ShapeKit.MakePen(spec with { Border = true, Width = Math.Max(1, spec.Width) }, Canvas.Zoom) : null);
            using (ctx.PushOpacity(spec.Opacity))
                ctx.DrawGeometry(ShapeKit.MakeFill(spec), pen, ShapeKit.Build(spec with { Corner = spec.Corner * Canvas.Zoom }, screen));
        };
    }

    private KeyModifiers Keyboard() => _lastModifiers;
    private KeyModifiers _lastModifiers;

    /// <summary>Con Maiusc la forma resta proporzionata (quadrato, cerchio…).</summary>
    private static Rect ShapeRect(Point a, Point b, KeyModifiers mods)
    {
        var dx = b.X - a.X; var dy = b.Y - a.Y;
        if (mods.HasFlag(KeyModifiers.Shift)) { var m = Math.Max(Math.Abs(dx), Math.Abs(dy)); dx = Math.Sign(dx == 0 ? 1 : dx) * m; dy = Math.Sign(dy == 0 ? 1 : dy) * m; }
        return new Rect(Math.Min(a.X, a.X + dx), Math.Min(a.Y, a.Y + dy), Math.Abs(dx), Math.Abs(dy));
    }

    private ShapeSpec CurrentShapeSpec() => new(CurrentShapeKind, ShapeFillOpt.IsChecked == true, _tools.Color,
        ShapeBorderOpt.IsChecked == true || CurrentShapeKind == ShapeKind.Line, CurrentShapeKind == ShapeKind.Line ? _tools.Color : _tools.BackgroundColor,
        BorderWidthOpt.Value, (BorderStyle)Math.Max(0, BorderStyleBox.SelectedIndex), CornerOpt.Value, (int)PointsOpt.Value, OpacityOpt.Value / 100);

    private void CommitShape(Point a, Point b)
    {
        var spec = CurrentShapeSpec();
        Rect r;
        if (spec.Kind == ShapeKind.Line) r = new Rect(a, b);   // la linea segue la diagonale esatta
        else r = ShapeRect(a, b, _lastModifiers);
        if (spec.Kind != ShapeKind.Line && (r.Width < 1 || r.Height < 1)) return;
        if (spec.Kind == ShapeKind.Line && Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y) < 1) return;
        if (spec.Kind == ShapeKind.Line)
        {
            // La diagonale dipende dal verso del trascinamento: rasterizza in un rettangolo normalizzato e specchia se serve.
            var norm = new Rect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
            if (Render(spec, norm, flipY: (b.X - a.X) * (b.Y - a.Y) < 0) is { } li) PasteShape(li, spec);
            return;
        }
        if (Render(spec, r, false) is { } img) PasteShape(img, spec);
    }

    private static (int x, int y, int w, int h, byte[] rgba)? Render(ShapeSpec s, Rect r, bool flipY)
    {
        var img = ShapeKit.Render(s, r);
        if (img is not { } v || !flipY) return img;
        // Specchio verticale dei pixel attorno al centro del buffer (diagonale ↗ invece di ↘).
        var rgba = new byte[v.rgba.Length];
        for (var y = 0; y < v.h; y++) Buffer.BlockCopy(v.rgba, y * v.w * 4, rgba, (v.h - 1 - y) * v.w * 4, v.w * 4);
        return (v.x, v.y, v.w, v.h, rgba);
    }

    private void PasteShape((int x, int y, int w, int h, byte[] rgba) img, ShapeSpec spec)
    {
        _doc.PasteAsNewLayer(new ClipPixels(img.w, img.h, img.rgba, img.x, img.y), Stilo.Office.Core.Loc.T("img.shape"));
    }
}
