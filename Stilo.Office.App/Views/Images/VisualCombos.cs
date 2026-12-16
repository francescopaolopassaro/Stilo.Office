using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;

namespace Stilo.Office.App.Views.Images;

/// <summary>Combo con anteprima vera dello stile (forma, tratto, carattere) accanto al nome, come nei menu di Paint.</summary>
internal static class VisualCombos
{
    private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#6B6558"));

    private static Control Row(Control preview, string text, double previewWidth)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions($"{previewWidth + 8},*"), MinHeight = 26 };
        preview.HorizontalAlignment = HorizontalAlignment.Left; preview.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(preview);
        var t = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(t, 1); g.Children.Add(t);
        return g;
    }

    /// <summary>Sostituisce le voci testuali con righe "icona della forma + nome".</summary>
    public static void Shapes(ComboBox box)
    {
        var names = box.Items.OfType<ComboBoxItem>().Select(i => i.Content?.ToString() ?? "").ToList();
        var sel = Math.Max(0, box.SelectedIndex); box.Items.Clear();
        for (var i = 0; i < names.Count && i < Enum.GetValues<ShapeKind>().Length; i++)
        {
            var spec = new ShapeSpec((ShapeKind)i, false, (0, 0, 0), true, (0x6B, 0x65, 0x58), 1.5, BorderStyle.Solid, 25, 5, 1);
            var icon = new Avalonia.Controls.Shapes.Path { Data = ShapeKit.Build(spec, new Rect(1, 1, 22, 18)), Stroke = Ink, StrokeThickness = 1.5, Width = 24, Height = 20, StrokeJoin = PenLineJoin.Round };
            box.Items.Add(new ComboBoxItem { Content = Row(icon, names[i], 24) });
        }
        box.SelectedIndex = Math.Min(sel, box.Items.Count - 1);
    }

    /// <summary>Voci con un tratto campione (continuo, trattini, punti, trattino-punto).</summary>
    public static void LineStyles(ComboBox box)
    {
        var names = box.Items.OfType<ComboBoxItem>().Select(i => i.Content?.ToString() ?? "").ToList();
        var sel = Math.Max(0, box.SelectedIndex); box.Items.Clear();
        for (var i = 0; i < names.Count && i < 4; i++)
        {
            var pen = ShapeKit.MakePen(new ShapeSpec(ShapeKind.Line, false, (0, 0, 0), true, (0x6B, 0x65, 0x58), 2, (BorderStyle)i, 0, 0, 1))!;
            var line = new Avalonia.Controls.Shapes.Line { StartPoint = new Point(0, 8), EndPoint = new Point(54, 8), Stroke = Ink, StrokeThickness = 2, Width = 54, Height = 16, StrokeLineCap = pen.LineCap, StrokeDashArray = pen.DashStyle is { } d ? new Avalonia.Collections.AvaloniaList<double>(d.Dashes) : null };
            box.Items.Add(new ComboBoxItem { Content = Row(line, names[i], 54) });
        }
        box.SelectedIndex = Math.Min(sel, box.Items.Count - 1); box.Width = Math.Max(box.Width, 150);
    }

    /// <summary>Ogni nome di carattere è scritto con il carattere stesso.</summary>
    public static void Fonts(ComboBox box) =>
        box.ItemTemplate = new FuncDataTemplate<string>((name, _) => new TextBlock { Text = name, FontFamily = name is null ? FontFamily.Default : new FontFamily(name), FontSize = 15, Margin = new Thickness(0, 1) });
}
