using Avalonia.Controls;
using Avalonia.Interactivity;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>
/// Dialogo «Ridimensiona» completo: unità (px, %, cm, mm, pollici), risoluzione, proporzioni e metodo di ricampionamento.
/// Restituisce <c>(w, h, metodo)</c> in pixel o null.
/// </summary>
public sealed partial class ResizeImageWindow : Window
{
    private readonly int _origW, _origH;
    private readonly double _ratio;
    private int _pxW, _pxH;
    private double _dpi = 72;
    private bool _busy;

    public ResizeImageWindow() : this(1, 1) { }

    /// <summary>Risoluzione scelta nel dialogo (pixel per pollice).</summary>
    public double Dpi => _dpi;

    public ResizeImageWindow(int width, int height, double dpi = 0)
    {
        InitializeComponent();
        if (dpi >= 1) _dpi = Math.Clamp(dpi, 1, 2400);
        (_origW, _origH, _pxW, _pxH) = (width, height, width, height);
        _ratio = (double)width / height;
        Refresh();
    }

    private int Unit => Math.Max(0, UnitBox.SelectedIndex);
    private bool Resample => ResampleBox.IsChecked == true || Unit == 1;

    /// <summary>Quanti «pixel» valgono 1 unità visualizzata lungo l'asse con <paramref name="origPx"/> pixel originali.</summary>
    private double ToUnit(double px, int origPx) => Unit switch
    {
        0 => px,
        1 => px / origPx * 100,
        2 => px / _dpi * 2.54,
        3 => px / _dpi * 25.4,
        _ => px / _dpi,
    };

    private double FromUnit(double v, int origPx) => Unit switch
    {
        0 => v,
        1 => v / 100 * origPx,
        2 => v / 2.54 * _dpi,
        3 => v / 25.4 * _dpi,
        _ => v * _dpi,
    };

    private void Refresh()
    {
        _busy = true;
        WidthBox.Value = (decimal)Math.Round(ToUnit(_pxW, _origW), 2);
        HeightBox.Value = (decimal)Math.Round(ToUnit(_pxH, _origH), 2);
        DpiBox.Value = (decimal)Math.Round(_dpi, 2);
        DpiBox.IsEnabled = Unit is not (0 or 1);
        MethodBox.IsEnabled = Resample;
        InfoText.Text = string.Format(Loc.T("img.resize.info"), _pxW, _pxH, _origW, _origH,
            Math.Round(_pxW / _dpi * 2.54, 2), Math.Round(_pxH / _dpi * 2.54, 2));
        _busy = false;
    }

    private void OnWidthChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_busy || WidthBox.Value is null) return;
        var v = (double)WidthBox.Value;
        if (Resample)
        {
            _pxW = Math.Max(1, (int)Math.Round(FromUnit(v, _origW)));
            if (KeepBox.IsChecked == true) _pxH = Math.Max(1, (int)Math.Round(_pxW / _ratio));
        }
        else if (Unit >= 2)   // pixel fissi: cambia la risoluzione
        {
            var inches = Unit == 2 ? v / 2.54 : Unit == 3 ? v / 25.4 : v;
            _dpi = Math.Clamp(_pxW / Math.Max(0.0001, inches), 1, 2400);
        }
        Refresh();
    }

    private void OnHeightChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_busy || HeightBox.Value is null) return;
        var v = (double)HeightBox.Value;
        if (Resample)
        {
            _pxH = Math.Max(1, (int)Math.Round(FromUnit(v, _origH)));
            if (KeepBox.IsChecked == true) _pxW = Math.Max(1, (int)Math.Round(_pxH * _ratio));
        }
        else if (Unit >= 2)
        {
            var inches = Unit == 2 ? v / 2.54 : Unit == 3 ? v / 25.4 : v;
            _dpi = Math.Clamp(_pxH / Math.Max(0.0001, inches), 1, 2400);
        }
        Refresh();
    }

    private void OnDpiChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_busy || DpiBox.Value is null) return;
        var d = Math.Max(1, (double)DpiBox.Value);
        if (Resample)   // la misura fisica resta, cambiano i pixel
        {
            _pxW = Math.Max(1, (int)Math.Round(_pxW / _dpi * d));
            _pxH = Math.Max(1, (int)Math.Round(_pxH / _dpi * d));
        }
        _dpi = d;
        Refresh();
    }

    private void OnUnitChanged(object? sender, SelectionChangedEventArgs e) { if (!_busy && IsInitialized) Refresh(); }

    private void OnResampleChanged(object? sender, RoutedEventArgs e)
    {
        if (_busy || !IsInitialized) return;
        if (!Resample) { _pxW = _origW; _pxH = _origH; }   // senza ricampionamento i pixel non cambiano
        Refresh();
    }

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        var mode = (ResampleMode)Math.Clamp(MethodBox.SelectedIndex, 0, 3);
        Close(((_pxW, _pxH, mode)) as (int, int, ResampleMode)?);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
