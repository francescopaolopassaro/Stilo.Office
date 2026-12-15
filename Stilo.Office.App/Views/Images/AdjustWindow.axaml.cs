using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Un parametro di una regolazione (uno slider nel dialogo).</summary>
public sealed class ParamVm : Observable
{
    private double _value;
    private readonly bool _decimal;

    public ParamVm(AdjustParam p, string label)
    {
        Label = label; Min = p.Min; Max = p.Max; _value = p.Default; _decimal = p.Decimal;
    }

    public string Label { get; }
    public double Min { get; }
    public double Max { get; }

    public double Value
    {
        get => _value;
        set { if (Set(ref _value, _decimal ? Math.Round(value, 2) : Math.Round(value))) Raise(nameof(Display)); }
    }

    public string Display => _value.ToString(_decimal ? "0.##" : "0", CultureInfo.InvariantCulture);
}

/// <summary>Regolazione/filtro parametrico con anteprima dal vivo sul livello attivo.</summary>
public sealed partial class AdjustWindow : Window
{
    private readonly ImageDoc _doc;
    private readonly AdjustOp _op;
    private readonly byte[] _original;
    private readonly List<ParamVm> _params;
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(60) };
    private bool _committed;
    private readonly Layer? _layer;
    private readonly double[] _origVals = [];

    public AdjustWindow() => InitializeComponent();

    public AdjustWindow(ImageDoc doc, AdjustOp op, Layer? layer = null) : this()
    {
        _doc = doc; _op = op; _layer = layer;
        if (layer?.AdjustValues is { } av) _origVals = (double[])av.Clone();
        _original = (byte[])doc.Active.Pixels.Clone();
        Title = Loc.T("img.adj." + op.Id);
        _params = op.Params.Select(p => new ParamVm(p, Loc.T($"img.adj.{op.Id}.{p.Key}"))).ToList();
        if (layer is not null) for (var i = 0; i < _params.Count && i < _origVals.Length; i++) _params[i].Value = _origVals[i];
        foreach (var p in _params) p.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ParamVm.Value)) Schedule(); };
        ParamList.ItemsSource = _params;
        PreviewBox.IsVisible = _params.Count > 0;
        PreviewBox.IsCheckedChanged += (_, _) => Schedule();

        _debounce.Tick += (_, _) => { _debounce.Stop(); Refresh(); };
        Opened += (_, _) => Refresh();
        Closing += (_, _) =>
        {
            _debounce.Stop();
            if (_committed) return;
            if (_layer is not null) { _layer.AdjustValues = _origVals; _layer.InvalidateStyle(); _doc.NotifyChanged(false); }
            else AdjustOps.Cancel(_doc, _original);
        };
    }

    private double[] Values => _params.Select(p => p.Value).ToArray();

    private void Schedule() { _debounce.Stop(); _debounce.Start(); }

    private void Refresh()
    {
        if (_layer is not null)
        {
            _layer.AdjustValues = PreviewBox.IsChecked == true ? Values : _origVals; _layer.InvalidateStyle(); _doc.NotifyChanged(false);
            return;
        }
        if (PreviewBox.IsChecked == true) AdjustOps.Preview(_doc, _original, _op, Values);
        else AdjustOps.Cancel(_doc, _original);
    }

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        _committed = true;
        if (_layer is not null) { var nv = Values; _layer.AdjustValues = _origVals; _doc.SetAdjustment(_layer, nv, null); Close(true); return; }
        AdjustOps.Commit(_doc, _original, _op, Values);
        Close(true);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}
