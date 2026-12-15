using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Un campione di colore della tavolozza.</summary>
public sealed class SwatchVm(string hex)
{
    public string Hex { get; } = hex;
    public IBrush Brush { get; } = new SolidColorBrush(Color.Parse(hex));
    public (byte r, byte g, byte b) Rgb { get; } = (Color.Parse(hex).R, Color.Parse(hex).G, Color.Parse(hex).B);
}

/// <summary>Dock «Colore | Campioni»: chip primo piano/sfondo, selettore HSB, cursori RGB, esadecimale e campioni. Layout in AXAML.</summary>
public sealed partial class ColorPanel : UserControl
{
    private static readonly string[] DefaultSwatches =
    [
        "#000000", "#404040", "#808080", "#BFBFBF", "#FFFFFF", "#8A7F6A", "#9C7434", "#C9A24E", "#E3C06B", "#F5E9C8",
        "#A33A3A", "#D93025", "#E7A66A", "#B4602A", "#F2C94C", "#7FB69A", "#2F7A5C", "#1B5E3C", "#2C6FB7", "#6FA8DC",
        "#6D3FD6", "#B79BF0", "#D98282", "#F4B6C2", "#3B2F1E", "#704214", "#C68642", "#F1C27D", "#FFE0BD", "#1F2430",
    ];

    private readonly ToolController _tools;
    private readonly ObservableCollection<SwatchVm> _swatches = new(DefaultSwatches.Select(h => new SwatchVm(h)));
    private readonly Slider[] _rgb;
    private readonly TextBlock[] _rgbText;
    private double _h, _s, _v = 1;
    private bool _syncing;

    /// <summary>Solo per l'anteprima del designer.</summary>
    public ColorPanel() : this(new ToolController(new ImageDoc(1, 1, true))) { }

    public ColorPanel(ToolController tools)
    {
        InitializeComponent();
        _tools = tools;
        _rgb = [RedSlider, GreenSlider, BlueSlider];
        _rgbText = [RedText, GreenText, BlueText];
        Swatches.ItemsSource = _swatches;

        for (var i = 0; i < 3; i++)
        {
            var idx = i;
            _rgb[i].PropertyChanged += (_, e) =>
            {
                if (e.Property != RangeBase.ValueProperty || _syncing) return;
                var c = Current();
                var arr = new[] { c.r, c.g, c.b };
                arr[idx] = (byte)Math.Round(_rgb[idx].Value);
                Apply((arr[0], arr[1], arr[2]));
            };
        }
        Chips.TargetChanged += _ => Sync();
        Sv.PickedSv += (s, v) => { _s = s; _v = v; FromHsv(); };
        Hue.PickedHue += h => { _h = h; FromHsv(); };
        Sync();
    }

    private (byte r, byte g, byte b) Current() => Chips.EditBackground ? _tools.BackgroundColor : _tools.Color;

    private void Apply((byte r, byte g, byte b) c, bool fromHex = false)
    {
        if (Chips.EditBackground) _tools.BackgroundColor = c; else _tools.Color = c;
        Sync(fromHex, keepHsv: false);
    }

    private void FromHsv()
    {
        var c = ColorMath.HsvToRgb(_h, _s, _v);
        if (Chips.EditBackground) _tools.BackgroundColor = c; else _tools.Color = c;
        Sync(false, keepHsv: true);
    }

    /// <summary>Riallinea la UI ai colori dello strumento (chiamare dopo contagocce, scambio, ecc.).</summary>
    public void Sync() => Sync(false, keepHsv: false);

    private void Sync(bool fromHex, bool keepHsv)
    {
        _syncing = true;
        var c = Current();
        if (!keepHsv)
        {
            var (h, s, v) = ColorMath.RgbToHsv(c.r, c.g, c.b);
            if (s > 0 && v > 0) _h = h;       // sui grigi la tinta resta quella di prima
            _s = s; _v = v;
        }
        Chips.Foreground = _tools.Color; Chips.Background = _tools.BackgroundColor; Chips.InvalidateVisual();
        Sv.Hue = _h; Sv.Saturation = _s; Sv.Value = _v; Sv.InvalidateVisual();
        Hue.Hue = _h; Hue.InvalidateVisual();
        var vals = new[] { c.r, c.g, c.b };
        for (var i = 0; i < 3; i++) { _rgb[i].Value = vals[i]; _rgbText[i].Text = vals[i].ToString(); }
        if (!fromHex) HexBox.Text = ColorMath.ToHex(c.r, c.g, c.b);
        _syncing = false;
    }

    public void Swap() { _tools.SwapColors(); Sync(); }
    public void Reset() { _tools.ResetColors(); Sync(); }

    private void OnSwap(object? sender, RoutedEventArgs e) => Swap();
    private void OnReset(object? sender, RoutedEventArgs e) => Reset();

    private void OnHexChanged(object? sender, TextChangedEventArgs e)
    {
        if (!_syncing && HexBox.Text is { Length: >= 4 } text && ColorMath.TryParseHex(text, out var c)) Apply(c, fromHex: true);
    }

    private void OnAddSwatch(object? sender, RoutedEventArgs e)
    {
        var c = Current();
        _swatches.Insert(0, new SwatchVm(ColorMath.ToHex(c.r, c.g, c.b)));
    }

    private void OnSwatchPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Border { DataContext: SwatchVm sw } border) return;
        // Ctrl/clic destro = sfondo, clic = primo piano (come i campioni di PhotoCraft/Photoshop).
        var bg = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.GetCurrentPoint(border).Properties.IsRightButtonPressed;
        if (bg) _tools.BackgroundColor = sw.Rgb; else _tools.Color = sw.Rgb;
        Sync();
    }
}
