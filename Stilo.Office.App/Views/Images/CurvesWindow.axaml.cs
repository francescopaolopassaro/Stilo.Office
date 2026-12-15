using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Dialogo «Curve»: curva master e per canale R/G/B con anteprima dal vivo sul livello attivo.</summary>
public sealed partial class CurvesWindow : Window
{
    private readonly ImageDoc _doc = null!;
    private readonly byte[] _original = [];
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private bool _committed;
    private readonly Layer? _layer;
    private readonly string? _origCurves;

    public CurvesWindow() => InitializeComponent();

    public CurvesWindow(ImageDoc doc, Layer? layer = null) : this()
    {
        _doc = doc; _layer = layer; _origCurves = layer?.AdjustCurves;
        _original = layer is null ? (byte[])doc.Active.Pixels.Clone() : [];
        if (layer is not null) { var cs = Stilo.Office.Images.Engine.Curves.Parse(layer.AdjustCurves); for (var i = 0; i < 4; i++) Editor.Curves[i] = cs[i]; }
        Editor.Histogram = Stilo.Office.Images.Engine.Curves.Histogram(layer is null ? _original : doc.Flatten());
        Editor.Changed += () => { _debounce.Stop(); _debounce.Start(); };
        PreviewBox.IsCheckedChanged += (_, _) => Refresh();
        _debounce.Tick += (_, _) => { _debounce.Stop(); Refresh(); };
        Closing += (_, _) =>
        {
            _debounce.Stop();
            if (_committed) return;
            if (_layer is not null) { _layer.AdjustCurves = _origCurves; _layer.InvalidateStyle(); _doc.NotifyChanged(false); }
            else AdjustOps.Cancel(_doc, _original);
        };
    }

    private AdjustOp Op() => Stilo.Office.Images.Engine.Curves.MakeOp(Editor.Curves);

    private void Refresh()
    {
        if (_doc is null) return;
        if (_layer is not null)
        {
            _layer.AdjustCurves = PreviewBox.IsChecked == true ? Stilo.Office.Images.Engine.Curves.Serialize(Editor.Curves) : _origCurves; _layer.InvalidateStyle(); _doc.NotifyChanged(false);
            return;
        }
        if (PreviewBox.IsChecked == true) AdjustOps.Preview(_doc, _original, Op(), []);
        else AdjustOps.Cancel(_doc, _original);
    }

    private void OnChannel(object? sender, SelectionChangedEventArgs e) { if (Editor is null) return; Editor.Channel = Math.Max(0, ChannelBox.SelectedIndex); Editor.InvalidateVisual(); }
    private void OnReset(object? sender, RoutedEventArgs e) => Editor.ResetChannel();

    private void OnPreset(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string t }) return;
        Editor.SetPreset(t switch
        {
            "contrast" => x => x < 0.5 ? 2 * x * x : 1 - 2 * (1 - x) * (1 - x),
            "lighter" => x => Math.Pow(x, 0.7),
            "darker" => x => Math.Pow(x, 1.4),
            _ => x => 1 - x,
        });
    }

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        _committed = true;
        if (_layer is not null) { var s = Stilo.Office.Images.Engine.Curves.Serialize(Editor.Curves); _layer.AdjustCurves = _origCurves; _doc.SetAdjustment(_layer, [], s); Close(true); return; }
        AdjustOps.Commit(_doc, _original, Op(), []);
        Close(true);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}
