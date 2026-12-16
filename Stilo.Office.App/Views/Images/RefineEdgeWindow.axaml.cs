using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Seleziona e maschera: leviga, sposta il bordo, sfuma, contrasta, rileva il bordo e sceglie come vedere e dove mandare il risultato.</summary>
public sealed partial class RefineEdgeWindow : Window
{
    private readonly ImageDoc _doc;
    private readonly byte[] _base;
    private readonly SelectionViewMode _oldView;

    public RefineEdgeWindow() : this(new ImageDoc(1, 1, true)) { }

    public RefineEdgeWindow(ImageDoc doc)
    {
        InitializeComponent();
        _doc = doc; _base = (byte[]?)doc.SelectionMask?.Clone() ?? []; _oldView = doc.SelectionView;
        foreach (var o in new[] { SmoothOpt, ShiftOpt, FeatherOpt, ContrastOpt, EdgeOpt }) o.ValueChanged += _ => Apply(false);
        foreach (var m in Enum.GetValues<SelectionViewMode>())
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            row.Children.Add(new Border { CornerRadius = new CornerRadius(5), ClipToBounds = true, BorderBrush = new SolidColorBrush(Color.Parse("#33000000")), BorderThickness = new Thickness(1), Child = new Avalonia.Controls.Image { Source = Thumb(m), Width = 56, Height = 34 } });
            row.Children.Add(new TextBlock { Text = Loc.T("img.refine.view." + m.ToString().ToLowerInvariant()), VerticalAlignment = VerticalAlignment.Center });
            ViewBox.Items.Add(new ComboBoxItem { Content = row });
        }
        ViewBox.SelectedIndex = (int)doc.SelectionView; ViewBox.SelectionChanged += (_, _) => { if (ViewBox.SelectedIndex >= 0) _doc.SelectionView = (SelectionViewMode)ViewBox.SelectedIndex; };
        OutBox.ItemsSource = new[] { Loc.T("img.refine.out.sel"), Loc.T("img.refine.out.mask"), Loc.T("img.refine.out.newmask") }; OutBox.SelectedIndex = 0;
        Closed += (_, _) => _doc.SelectionView = _oldView;
    }

    /// <summary>Miniatura sintetica del modo: un disco rosso su sfondo a sfumatura, con selezione sul disco.</summary>
    private static WriteableBitmap Thumb(SelectionViewMode mode, int w = 56, int h = 34)
    {
        var buf = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var o = (y * w + x) * 4; double dx = x - w / 2.0, dy = y - h / 2.0; var inside = dx * dx / 144 + dy * dy / 64 <= 1; var k = inside ? 1.0 : 0.0;
                double r = inside ? 210 : 120 + 80.0 * x / w, g = inside ? 70 : 170 - 40.0 * y / h, b = inside ? 60 : 200;
                switch (mode)
                {
                    case SelectionViewMode.Overlay: if (!inside) { r = r * 0.5 + 127; g *= 0.5; b *= 0.5; } break;
                    case SelectionViewMode.OnWhite: if (!inside) r = g = b = 255; break;
                    case SelectionViewMode.OnBlack: if (!inside) r = g = b = 0; break;
                    case SelectionViewMode.Mask: r = g = b = k * 255; break;
                    default: if (Math.Abs(dx * dx / 144 + dy * dy / 64 - 1) < 0.13 && ((x + y) / 3) % 2 == 0) r = g = b = 255; break;
                }
                buf[o] = (byte)b; buf[o + 1] = (byte)g; buf[o + 2] = (byte)r; buf[o + 3] = 255;
            }
        var bmp = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
        using (var fb = bmp.Lock()) System.Runtime.InteropServices.Marshal.Copy(buf, 0, fb.Address, buf.Length);
        return bmp;
    }

    private void Apply(bool commit)
    {
        if (_base.Length == 0) return;
        _doc.RefineSelectionEx(_base, (int)SmoothOpt.Value, (int)ShiftOpt.Value, (int)FeatherOpt.Value, (int)ContrastOpt.Value, (int)EdgeOpt.Value, commit);
    }

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        Apply(true);
        if (OutBox.SelectedIndex > 0) _doc.SelectionToLayerMask(OutBox.SelectedIndex == 2, DeconBox.IsChecked == true);
        Close(true);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) { if (_base.Length > 0) _doc.RefineSelection(_base, 0, 0, 0, 0, false); Close(false); }
}
