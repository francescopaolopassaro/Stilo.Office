using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Campione di colore che al clic apre lo stesso selettore del pannello Colore (quadrato S/L, tinta, RGB, esadecimale, campioni). Proprietà <see cref="Hex"/> a due vie.</summary>
public sealed class ColorPickerButton : Button
{
    public static readonly StyledProperty<string> HexProperty = AvaloniaProperty.Register<ColorPickerButton, string>(nameof(Hex), "#000000", defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);
    public string Hex { get => GetValue(HexProperty); set => SetValue(HexProperty, value); }

    private static readonly string[] Swatches =
    [
        "#000000", "#404040", "#808080", "#BFBFBF", "#FFFFFF", "#8A7F6A", "#9C7434", "#C9A24E", "#E3C06B", "#F5E9C8",
        "#A33A3A", "#D93025", "#E7A66A", "#B4602A", "#F2C94C", "#7FB69A", "#2F7A5C", "#1B5E3C", "#2C6FB7", "#6FA8DC",
        "#6D3FD6", "#B79BF0", "#D98282", "#F4B6C2", "#3B2F1E", "#704214", "#C68642", "#F1C27D", "#FFE0BD", "#1F2430",
    ];

    private readonly Border _chip = new() { Width = 24, Height = 24, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1) };
    private readonly SvSquare _sv = new() { Height = 130 };
    private readonly HueStrip _hue = new();
    private readonly TextBox _hexBox = new() { FontSize = 12, Width = 96 };
    private readonly Slider[] _rgb = [new() { Minimum = 0, Maximum = 255 }, new() { Minimum = 0, Maximum = 255 }, new() { Minimum = 0, Maximum = 255 }];
    private double _h, _s, _v = 1;
    private bool _busy;

    public ColorPickerButton()
    {
        Padding = new Thickness(2); Background = Brushes.Transparent; BorderThickness = new Thickness(0); HorizontalAlignment = HorizontalAlignment.Left; Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
        _chip.Bind(Border.BorderBrushProperty, this.GetResourceObservable("IeLine"));
        Content = _chip;
        var panel = new StackPanel { Spacing = 10, Width = 236 };
        panel.Children.Add(_sv); panel.Children.Add(_hue);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("16,*,34"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto") };
        var texts = new TextBlock[3];
        for (var i = 0; i < 3; i++)
        {
            var idx = i;
            var l = new TextBlock { Text = "RGB"[i].ToString(), FontSize = 12, VerticalAlignment = VerticalAlignment.Center }; Grid.SetRow(l, i);
            Grid.SetRow(_rgb[i], i); Grid.SetColumn(_rgb[i], 1); _rgb[i].VerticalAlignment = VerticalAlignment.Center;
            texts[i] = new TextBlock { FontSize = 11, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center }; Grid.SetRow(texts[i], i); Grid.SetColumn(texts[i], 2);
            grid.Children.Add(l); grid.Children.Add(_rgb[i]); grid.Children.Add(texts[i]);
            _rgb[i].PropertyChanged += (_, e) =>
            {
                if (e.Property != RangeBase.ValueProperty || _busy) return;
                var c = Cur(); var a = new[] { c.r, c.g, c.b }; a[idx] = (byte)Math.Round(_rgb[idx].Value); Set((a[0], a[1], a[2]), true);
            };
        }
        panel.Children.Add(grid);
        panel.Children.Add(_hexBox);
        var wrap = new WrapPanel();
        foreach (var hx in Swatches)
        {
            var c = Color.Parse(hx);
            var sw = new Border { Width = 20, Height = 20, Margin = new Thickness(0, 0, 4, 4), CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(c), BorderThickness = new Thickness(1), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
            sw.Bind(Border.BorderBrushProperty, this.GetResourceObservable("IeLine")); ToolTip.SetTip(sw, hx);
            sw.PointerPressed += (_, _) => Set((c.R, c.G, c.B), true);
            wrap.Children.Add(sw);
        }
        panel.Children.Add(wrap);
        Flyout = new Flyout { Content = panel, Placement = PlacementMode.BottomEdgeAlignedLeft };
        _sv.PickedSv += (s, v) => { _s = s; _v = v; Set(ColorMath.HsvToRgb(_h, _s, _v), false); };
        _hue.PickedHue += h => { _h = h; Set(ColorMath.HsvToRgb(_h, _s, _v), false); };
        _hexBox.TextChanged += (_, _) => { if (!_busy && _hexBox.Text is { Length: >= 4 } t && ColorMath.TryParseHex(t, out var c)) Set(c, true, fromHex: true); };
        Sync(false);
        ((Flyout)Flyout).Opened += (_, _) => Sync(true);
        _texts = texts;
    }

    private readonly TextBlock[] _texts;

    private (byte r, byte g, byte b) Cur() => ColorMath.TryParseHex(Hex, out var c) ? c : ((byte)0, (byte)0, (byte)0);

    private void Set((byte r, byte g, byte b) c, bool recomputeHsv, bool fromHex = false)
    {
        if (recomputeHsv) { var (h, s, v) = ColorMath.RgbToHsv(c.r, c.g, c.b); if (s > 0 && v > 0) _h = h; _s = s; _v = v; }
        Hex = ColorMath.ToHex(c.r, c.g, c.b);
        Sync(false, fromHex);
    }

    private void Sync(bool recompute, bool fromHex = false)
    {
        _busy = true;
        var c = Cur();
        if (recompute) { var (h, s, v) = ColorMath.RgbToHsv(c.r, c.g, c.b); if (s > 0 && v > 0) _h = h; _s = s; _v = v; }
        _chip.Background = new SolidColorBrush(Color.FromRgb(c.r, c.g, c.b));
        _sv.Hue = _h; _sv.Saturation = _s; _sv.Value = _v; _sv.InvalidateVisual(); _hue.Hue = _h; _hue.InvalidateVisual();
        var vals = new[] { c.r, c.g, c.b };
        for (var i = 0; i < 3; i++) { _rgb[i].Value = vals[i]; _texts[i].Text = vals[i].ToString(); }
        if (!fromHex) _hexBox.Text = Hex;
        _busy = false;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == HexProperty && !_busy && _texts is not null) Sync(true);
    }
}
