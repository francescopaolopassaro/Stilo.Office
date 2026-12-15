using Avalonia.Controls;
using Avalonia.Interactivity;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Trasforma selezione: scala, rotazione e spostamento della sola selezione (non dei pixel), con anteprima.</summary>
public sealed partial class SelTransformWindow : Window
{
    private readonly ImageDoc _doc;
    private readonly byte[] _base;
    private bool _syncing;

    public SelTransformWindow() : this(new ImageDoc(1, 1, true)) { }

    public SelTransformWindow(ImageDoc doc)
    {
        InitializeComponent();
        _doc = doc; _base = (byte[]?)doc.SelectionMask?.Clone() ?? [];
        foreach (var o in new[] { ScaleXOpt, ScaleYOpt, RotOpt, DxOpt, DyOpt }) o.ValueChanged += _ => Apply();
        ScaleXOpt.ValueChanged += v => { if (LinkOpt.IsChecked == true && !_syncing) { _syncing = true; ScaleYOpt.Value = v; _syncing = false; } };
    }

    private void Apply()
    {
        if (_syncing || _base.Length == 0) return;
        _doc.TransformSelection(_base, ScaleXOpt.Value / 100, ScaleYOpt.Value / 100, RotOpt.Value, DxOpt.Value, DyOpt.Value, checkpoint: false);
    }

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        if (_base.Length > 0) _doc.TransformSelection(_base, ScaleXOpt.Value / 100, ScaleYOpt.Value / 100, RotOpt.Value, DxOpt.Value, DyOpt.Value, checkpoint: true);
        Close(true);
    }

    private void OnCancel(object? sender, RoutedEventArgs e)
    {
        if (_base.Length > 0) _doc.TransformSelection(_base, 1, 1, 0, 0, 0, checkpoint: false);
        Close(false);
    }
}
