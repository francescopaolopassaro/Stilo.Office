using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

namespace Stilo.Office.App.Views.Images;

/// <summary>Dimensione tela: nuove dimensioni con punto di ancoraggio (i pixel non vengono ridimensionati). Restituisce <c>(w, h, ax, ay)</c> o null.</summary>
public sealed partial class CanvasSizeWindow : Window
{
    private static readonly string[] Arrows = ["↖", "↑", "↗", "←", "•", "→", "↙", "↓", "↘"];
    private readonly List<ToggleButton> _anchors = [];
    private readonly int _width, _height;
    private int _selected = 4;

    public CanvasSizeWindow() : this(1, 1) { }

    public CanvasSizeWindow(int width, int height)
    {
        InitializeComponent();
        (_width, _height) = (width, height);
        WidthBox.Value = width;
        HeightBox.Value = height;
        for (var i = 0; i < 9; i++)
        {
            var index = i;
            var b = new ToggleButton
            {
                Content = Arrows[i], IsChecked = i == _selected,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch,
                HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            };
            b.IsCheckedChanged += (_, _) =>
            {
                if (b.IsChecked != true) { if (_selected == index) b.IsChecked = true; return; }
                _selected = index;
                foreach (var o in _anchors) if (o != b) o.IsChecked = false;
            };
            _anchors.Add(b);
            AnchorGrid.Children.Add(b);
        }
    }

    private void OnOk(object? sender, RoutedEventArgs e) =>
        Close(((int)(WidthBox.Value ?? _width), (int)(HeightBox.Value ?? _height), _selected % 3 / 2.0, _selected / 3 / 2.0));

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
