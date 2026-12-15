using Avalonia.Controls;
using Avalonia.Interactivity;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views.Images;

/// <summary>Risultato del dialogo «Nuova immagine».</summary>
public sealed record NewImageSpec(string Name, int Width, int Height, (byte r, byte g, byte b)? Background);

/// <summary>Dialogo «Nuova immagine»: nome, dimensioni in pixel (con preset e orientamento) e sfondo.</summary>
public sealed partial class NewImageWindow : Window
{
    // (chiave del nome, larghezza, altezza): il nome localizzato è completato dalle dimensioni.
    private static readonly (string key, int w, int h)[] Presets =
    [
        ("img.new.p.custom", 0, 0), ("img.new.p.fullhd", 1920, 1080), ("img.new.p.hd", 1280, 720),
        ("img.new.p.web", 1024, 768), ("img.new.p.social", 1080, 1080), ("img.new.p.icon", 512, 512),
        ("img.new.p.a4300", 2480, 3508), ("img.new.p.a472", 595, 842), ("img.new.p.banner", 1500, 500),
    ];

    private bool _syncing;

    public NewImageWindow()
    {
        InitializeComponent();
        NameBox.Text = Loc.T("img.new.name.default");
        foreach (var (key, w, h) in Presets)
            PresetBox.Items.Add(w == 0 ? Loc.T(key) : $"{Loc.T(key)} — {w} × {h}");
        PresetBox.SelectedIndex = 2;
        UpdateInfo();
    }

    private void UpdateInfo() => InfoText.Text = $"{(long)((WidthBox.Value ?? 0) * (HeightBox.Value ?? 0)) / 1_000_000.0:0.0} MP";

    private void OnPresetChanged(object? sender, SelectionChangedEventArgs e)
    {
        var i = PresetBox.SelectedIndex;
        if (i <= 0 || _syncing) return;
        _syncing = true;
        WidthBox.Value = Presets[i].w;
        HeightBox.Value = Presets[i].h;
        _syncing = false;
        UpdateInfo();
    }

    private void OnSizeChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (InfoText is null || PresetBox is null) return;
        if (!_syncing) { _syncing = true; PresetBox.SelectedIndex = 0; _syncing = false; }
        UpdateInfo();
    }

    private void OnSwap(object? sender, RoutedEventArgs e) => (WidthBox.Value, HeightBox.Value) = (HeightBox.Value, WidthBox.Value);

    private void OnCreate(object? sender, RoutedEventArgs e)
    {
        var width = (int)(WidthBox.Value ?? 1280);
        var height = (int)(HeightBox.Value ?? 720);
        (byte, byte, byte)? color = BackgroundBox.SelectedIndex switch { 0 => (255, 255, 255), 1 => (0, 0, 0), 3 => (0xFA, 0xF8, 0xF3), _ => null };
        var name = string.IsNullOrWhiteSpace(NameBox.Text) ? Loc.T("img.new.name.default") : NameBox.Text.Trim();
        Close(new NewImageSpec(name, width, height, color));
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
