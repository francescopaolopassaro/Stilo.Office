using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Stilo.Office.App.Views.Ai;

/// <summary>L'icona ufficiale di Kodinn, disegnata con i suoi percorsi originali (gradiente verde-acqua) e ritagliata sui confini reali del disegno, così riempie tutto lo spazio.</summary>
public sealed class KodinnMark : Viewbox
{
    // La trasformazione dell'SVG originale: translate(215,737) scale(0.1,-0.1).
    private const double Sx = 0.1, Sy = -0.1, Tx = 215, Ty = 737;

    private static readonly (Geometry[] Shapes, Rect Box) Parsed = Make();

    private static (Geometry[], Rect) Make()
    {
        var shapes = KodinnMarkData.Paths.Select(Geometry.Parse).ToArray();
        Rect? box = null;
        foreach (var g in shapes)
        {
            var b = g.Bounds;   // nello spazio dei dati, prima della trasformazione
            var r = new Rect(Math.Min(Sx * b.Left + Tx, Sx * b.Right + Tx), Math.Min(Sy * b.Top + Ty, Sy * b.Bottom + Ty), Math.Abs(Sx) * b.Width, Math.Abs(Sy) * b.Height);
            box = box is null ? r : box.Value.Union(r);
        }
        var all = box ?? new Rect(0, 0, 1024, 1024);
        foreach (var g in shapes) g.Transform = new MatrixTransform(new Matrix(Sx, 0, 0, Sy, Tx - all.X, Ty - all.Y));
        return (shapes, all);
    }

    public KodinnMark()
    {
        Stretch = Stretch.Uniform;
        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 1, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#2BC5D4"), 0), new GradientStop(Color.Parse("#3FD9A8"), 0.5), new GradientStop(Color.Parse("#7BF576"), 1) },
        };
        var canvas = new Canvas { Width = Parsed.Box.Width, Height = Parsed.Box.Height };
        foreach (var g in Parsed.Shapes) canvas.Children.Add(new Avalonia.Controls.Shapes.Path { Data = g, Fill = fill });
        Child = canvas;
    }

    public KodinnMark(double size) : this() { Width = size; Height = size; }
}
