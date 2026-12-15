using Avalonia.Controls;
using Avalonia.Interactivity;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Stile livello nello stile di Photoshop: elenco effetti a sinistra, parametri a destra, anteprima dal vivo.</summary>
public sealed partial class LayerStyleWindow : Window
{
    private readonly ImageDoc _doc;
    private readonly Layer _layer;
    private readonly LayerStyle? _orig;
    private readonly LayerStyle _work;
    private bool _committed, _syncing;
    private readonly BlendMode _origMode;
    private readonly double _origOpacity;

    public LayerStyleWindow() => InitializeComponent();

    /// <param name="startEffect">Indice dell'effetto da aprire (0 = Ombra esterna …), o -1 per «Opzioni di fusione».</param>
    public LayerStyleWindow(ImageDoc doc, Layer layer, int startEffect = 0) : this()
    {
        _doc = doc; _layer = layer;
        _orig = layer.Style?.Clone();
        _work = layer.Style?.Clone() ?? new LayerStyle();
        _origMode = layer.Mode; _origOpacity = layer.Opacity;
        Title = Loc.T("img.style.title") + " — " + layer.Name;

        void Push() { if (PreviewBox.IsChecked == true) _doc.PreviewStyle(_layer, _work); }
        EffectVm V(StyleEffect fx, EffectKind k, string key, bool inner = false) => new(fx, _work, k, Loc.T(key), Push, inner);
        var items = new List<StyleItemVm> { new(Loc.T("img.style.blendopts"), null) };
        void Add(EffectVm vm, bool sub = false) => items.Add(new StyleItemVm(vm.Title, vm, sub));
        Add(V(_work.DropShadow, EffectKind.Shadow, "img.style.dropshadow"));
        Add(V(_work.InnerShadow, EffectKind.Shadow, "img.style.innershadow"));
        Add(V(_work.OuterGlow, EffectKind.Glow, "img.style.outerglow"));
        Add(V(_work.InnerGlow, EffectKind.Glow, "img.style.innerglow", inner: true));
        Add(V(_work.Bevel, EffectKind.Bevel, "img.style.bevel"));
        Add(V(_work.Bevel, EffectKind.BevelContour, "img.style.contour"), sub: true);
        Add(V(_work.Bevel, EffectKind.BevelTexture, "img.style.texture"), sub: true);
        Add(V(_work.Satin, EffectKind.Satin, "img.style.satin"));
        Add(V(_work.ColorOverlay, EffectKind.ColorOverlay, "img.style.overlay"));
        Add(V(_work.GradientOverlay, EffectKind.GradientOverlay, "img.style.gradient"));
        Add(V(_work.PatternOverlay, EffectKind.PatternOverlay, "img.style.patternov"));
        Add(V(_work.Stroke, EffectKind.Stroke, "img.style.stroke"));
        EffectList.ItemsSource = items;

        foreach (var m in Enum.GetValues<BlendMode>()) BlendBox.Items.Add(new ComboBoxItem { Content = Loc.T("img.blend." + m), Tag = m });
        BlendBox.SelectedIndex = (int)layer.Mode;
        BlendOpacity.Value = layer.Opacity * 100;
        BlendOpacityText.Text = Math.Round(layer.Opacity * 100) + "%";
        BlendBox.SelectionChanged += (_, _) => { if (!_syncing && BlendBox.SelectedItem is ComboBoxItem { Tag: BlendMode m }) _layer.Mode = m; Refresh(); };
        BlendOpacity.PropertyChanged += (_, e) =>
        {
            if (e.Property != Avalonia.Controls.Primitives.RangeBase.ValueProperty) return;
            _layer.Opacity = BlendOpacity.Value / 100; BlendOpacityText.Text = Math.Round(BlendOpacity.Value) + "%"; Refresh();
        };

        var target = startEffect < 0 ? null : _work.All.ElementAtOrDefault(startEffect);
        var at = target is null ? 0 : items.FindIndex(i => i.Effect is { } fe && ReferenceEquals(fe.Effect, target) && fe.Kind is not (EffectKind.BevelContour or EffectKind.BevelTexture));
        EffectList.SelectedIndex = Math.Max(0, at);
        Opened += (_, _) => Push();
        Closing += (_, _) => { if (!_committed) { _layer.Mode = _origMode; _layer.Opacity = _origOpacity; _doc.PreviewStyle(_layer, _orig); } };
    }

    private void Refresh() { if (PreviewBox.IsChecked == true) _doc.PreviewStyle(_layer, _work); }

    private void OnSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (EffectList.SelectedItem is not StyleItemVm item) return;
        BlendPage.IsVisible = item.Effect is null;
        Section.IsVisible = item.Effect is not null;
        if (item.Effect is { } fx)
        {
            Section.DataContext = fx;
            if (!fx.Enabled && fx.Kind is not (EffectKind.BevelContour or EffectKind.BevelTexture)) fx.Enabled = true;     // come in Photoshop: scegliere un effetto lo accende
        }
    }

    private void OnPreviewToggled(object? sender, RoutedEventArgs e)
    {
        if (_orig is null && _work is null) return;
        _doc.PreviewStyle(_layer, PreviewBox.IsChecked == true ? _work : _orig);
    }

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        _committed = true;
        var mode = _layer.Mode; var op = _layer.Opacity;
        _layer.Mode = _origMode; _layer.Opacity = _origOpacity;
        if (mode != _origMode) _doc.SetBlendMode(_layer, mode);
        if (Math.Abs(op - _origOpacity) > 1e-9) { _doc.SetOpacity(_layer, op); _doc.EndGesture(); }
        _layer.Style = _orig;               // ripristina: il checkpoint deve catturare lo stato precedente
        _layer.InvalidateStyle();
        _doc.SetStyle(_layer, _work);
        Close(true);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}
