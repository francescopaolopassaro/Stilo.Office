using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Secchiello con motivo: elenco con miniature vere dei motivi disegnate con i colori correnti.</summary>
public sealed partial class ImageEditorView
{
    private Border? _fillBar; private ComboBox? _fillPat; private bool _fillBusy;

    private static WriteableBitmap PatternThumb(int idx, (byte r, byte g, byte b) fg, (byte r, byte g, byte b) bg, bool transparentBg, int w = 52, int h = 28)
    {
        var buf = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var o = (y * w + x) * 4; var checker = ((x / 4 + y / 4) & 1) == 0 ? 255 : 218; byte r, g, b;
                if (idx < 0) { r = fg.r; g = fg.g; b = fg.b; }
                else if (Patterns.Sample(idx, x, y, 60) > 0.5) { r = fg.r; g = fg.g; b = fg.b; }
                else if (transparentBg) { r = g = b = (byte)checker; }
                else { r = bg.r; g = bg.g; b = bg.b; }
                buf[o] = b; buf[o + 1] = g; buf[o + 2] = r; buf[o + 3] = 255;
            }
        var bmp = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
        using (var fb = bmp.Lock()) System.Runtime.InteropServices.Marshal.Copy(buf, 0, fb.Address, buf.Length);
        return bmp;
    }

    private void InitFillPattern()
    {
        _fillPat = new ComboBox { Width = 190, MinHeight = 34 };
        var scale = new NumericUpDown { Minimum = 10, Maximum = 600, Value = (decimal)_tools.FillPatternScale, FormatString = "0", Width = 100 };
        ToolTip.SetTip(scale, Loc.T("img.fill.scale"));
        var transp = new CheckBox { Content = Loc.T("img.fillpat.transparent") };
        _fillPat.SelectionChanged += (_, _) => { if (!_fillBusy) _tools.FillPattern = _fillPat.SelectedIndex - 1; };
        scale.ValueChanged += (_, _) => _tools.FillPatternScale = (double)(scale.Value ?? 100);
        transp.IsCheckedChanged += (_, _) => { _tools.FillPatternTransparentBg = transp.IsChecked == true; RefreshFillPatternList(); };
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(new TextBlock { Text = Loc.T("img.fillpat.label"), VerticalAlignment = VerticalAlignment.Center });
        sp.Children.Add(_fillPat); sp.Children.Add(scale); sp.Children.Add(transp);
        _fillBar = new Border { Child = sp, IsVisible = false }; _fillBar.Classes.Add("group"); OptionsPanel.Children.Add(_fillBar);
        _fillBar.PointerEntered += (_, _) => { if (_fillPat is { IsDropDownOpen: false }) RefreshFillPatternList(); };
    }

    private void RefreshFillPatternList()
    {
        if (_fillPat is null) return; _fillBusy = true; var sel = _tools.FillPattern + 1; _fillPat.Items.Clear();
        for (var i = -1; i < Patterns.Count; i++)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(new Border { CornerRadius = new CornerRadius(5), ClipToBounds = true, Child = new Avalonia.Controls.Image { Source = PatternThumb(i, _tools.Color, _tools.BackgroundColor, _tools.FillPatternTransparentBg), Width = 52, Height = 28 } });
            row.Children.Add(new TextBlock { Text = i < 0 ? Loc.T("img.fillpat.solid") : Loc.T("img.style.pattern." + Patterns.Id(i)), VerticalAlignment = VerticalAlignment.Center });
            _fillPat.Items.Add(new ComboBoxItem { Content = row });
        }
        _fillPat.SelectedIndex = Math.Clamp(sel, 0, Patterns.Count); _fillBusy = false;
    }
}
