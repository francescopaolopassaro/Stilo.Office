using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Riga dell'elenco livelli.</summary>
public sealed class LayerVm : Observable
{
    private static readonly IBrush Soft = new SolidColorBrush(Color.Parse("#FBF5E6"));
    private static readonly IBrush Gold = new SolidColorBrush(Color.Parse("#9C7434"));
    private static readonly IBrush Plain = new SolidColorBrush(Color.Parse("#FFFEFB"));
    private static readonly IBrush Clear = Brushes.Transparent;
    private static readonly Geometry Eye = Geometry.Parse("M1 12s4-7 11-7 11 7 11 7-4 7-11 7S1 12 1 12z M12 9a3 3 0 100 6 3 3 0 000-6z");
    private static readonly Geometry EyeOff = Geometry.Parse("M17.9 17.9A10.9 10.9 0 0112 20C5 20 1 12 1 12a18.5 18.5 0 015.1-5.9 M9.9 4.2A9 9 0 0112 4c7 0 11 8 11 8a18.5 18.5 0 01-2.2 3.2 M1 1l22 22");

    private string _name;
    private bool _editing;

    public LayerVm(Layer layer, int index, bool active, bool collapsed)
    {
        Layer = layer; Index = index; _name = layer.Name;
        Active = active; Collapsed = collapsed;
    }

    private static readonly IBrush Dim = new SolidColorBrush(Color.Parse("#B9AE96"));
    private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#1F2430"));
    private static readonly Geometry Down = Geometry.Parse("M6 9l6 6 6-6");
    private static readonly Geometry Right = Geometry.Parse("M9 6l6 6-6 6");
    public bool Collapsed { get; }
    public bool IsGroup => Layer.IsGroup;
    public bool NotGroup => !Layer.IsGroup;
    public Thickness Indent => new(Layer.Depth * 14, 0, 0, 0);
    public Geometry ChevronIcon => Collapsed ? Right : Down;
    public IBrush FxBrush => HasFx ? Gold : Dim;
    public IBrush LockBrush => Locked ? Ink : Dim;

    public Layer Layer { get; }
    public int Index { get; }
    public bool Active { get; }
    public bool Selected { get; init; }
    public string Name { get => _name; set => Set(ref _name, value); }
    public bool Editing { get => _editing; set => Set(ref _editing, value); }
    public bool HasFx => Layer.Style is { IsEmpty: false };
    public bool HasMask => Layer.Mask is not null;
    public bool IsAdjust => Layer.IsAdjustment;
    public bool IsPixel => !Layer.IsGroup && !Layer.IsAdjustment;
    public bool Locked => Layer.LockAll || Layer.LockTransparency;
    public bool CanLock => !Layer.IsGroup;
    public double RowOpacity => Layer.Visible ? 1 : 0.5;
    public IBrush RowBackground => Active ? Soft : Selected ? new SolidColorBrush(Color.Parse("#F6EEDB")) : Plain;
    public IBrush RowBorder => Active ? Gold : Selected ? new SolidColorBrush(Color.Parse("#C9A24E")) : Clear;
    public BoxShadows RowShadow => Active ? BoxShadows.Parse("0 2 8 -3 #409C7434") : BoxShadows.Parse("0 1 2 0 #0F000000");
    public Geometry EyeIcon => Layer.Visible ? Eye : EyeOff;
}

/// <summary>Riga «Effetti» o un singolo effetto sotto un livello (come nel pannello Livelli di Photoshop).</summary>
public sealed class EffectRowVm
{
    public EffectRowVm(Layer layer, int index, string title, bool header, bool on)
    {
        Layer = layer; Index = index; Title = title; IsHeader = header; On = on;
    }
    public Layer Layer { get; }
    public int Index { get; }
    public string Title { get; }
    public bool IsHeader { get; }
    public bool On { get; }
    public bool IsEffect => !IsHeader;
    public int Depth { get; init; }
    public Thickness Indent => new(Layer.Depth * 14 + 34, 0, 0, 0);
    public double RowOpacity => On ? 1 : 0.45;
    public Geometry EyeIcon => On ? EyeOn : EyeOff;
    private static readonly Geometry EyeOn = Geometry.Parse("M1 12s4-7 11-7 11 7 11 7-4 7-11 7S1 12 1 12z M12 9a3 3 0 100 6 3 3 0 000-6z");
    private static readonly Geometry EyeOff = Geometry.Parse("M17.9 17.9A10.9 10.9 0 0112 20C5 20 1 12 1 12a18.5 18.5 0 015.1-5.9 M9.9 4.2A9 9 0 0112 4c7 0 11 8 11 8a18.5 18.5 0 01-2.2 3.2 M1 1l22 22");
}

/// <summary>Miniatura di un livello (scacchiera + pixel ridotti), nitida anche su schermi ad alta densità.</summary>
public sealed class LayerThumb : Control
{
    private const int Max = 40;
    internal static event Action<Layer>? Changed;
    internal static void Notify(Layer l) => Changed?.Invoke(l);

    /// <summary>true = mostra la maschera di livello al posto dei pixel.</summary>
    public bool IsMask { get; set; }
    private LayerVm? _vm;
    private Layer? _layer;
    private WriteableBitmap? _bmp;
    private int _tw, _th;

    public LayerThumb() { DataContextChanged += (_, _) => Init(); }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Changed += OnChanged; Init(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Changed -= OnChanged; }
    private void OnChanged(Layer l) { if (ReferenceEquals(l, _layer)) Refresh(); }

    private void Init()
    {
        if (DataContext is LayerVm cur) { _vm = cur; InvalidateVisual(); }
        if (DataContext is not LayerVm vm || ReferenceEquals(vm.Layer, _layer)) return;
        _layer = vm.Layer;
        var scale = Math.Min((double)Max / _layer.Width, (double)Max / _layer.Height);
        Width = Math.Max(6, Math.Round(_layer.Width * scale));
        Height = Math.Max(6, Math.Round(_layer.Height * scale));
        // Il doppio dei pixel logici: resta nitida con scala 200%.
        _tw = Math.Max(2, (int)Width * 2); _th = Math.Max(2, (int)Height * 2);
        _bmp = new WriteableBitmap(new PixelSize(_tw, _th), new Vector(192, 192), PixelFormat.Bgra8888, AlphaFormat.Premul);
        Refresh();
    }

    public void Refresh()
    {
        if (_layer is null || _bmp is null) return;
        if (IsMask && _layer.Mask is null) return;
        var px = _layer.Pixels; var mk = IsMask ? _layer.Mask : null;
        var buf = new byte[_tw * _th * 4];
        for (var y = 0; y < _th; y++)
            for (var x = 0; x < _tw; x++)
            {
                var sx = Math.Min(_layer.Width - 1, x * _layer.Width / _tw);
                var sy = Math.Min(_layer.Height - 1, y * _layer.Height / _th);
                var s = (sy * _layer.Width + sx) * 4;
                var o = (y * _tw + x) * 4;
                if (mk is not null) { var gv = mk[sy * _layer.Width + sx]; buf[o] = buf[o + 1] = buf[o + 2] = gv; buf[o + 3] = 255; continue; }
                var a = px[s + 3];
                buf[o] = (byte)(px[s + 2] * a / 255);
                buf[o + 1] = (byte)(px[s + 1] * a / 255);
                buf[o + 2] = (byte)(px[s] * a / 255);
                buf[o + 3] = a;
            }
        using (var fb = _bmp.Lock())
            for (var y = 0; y < _th; y++) Marshal.Copy(buf, y * _tw * 4, fb.Address + y * fb.RowBytes, _tw * 4);
        InvalidateVisual();
    }

    private static readonly IBrush White = Brushes.White, Check = new SolidColorBrush(Color.Parse("#E9E3D3"));
    private static readonly IPen Sel = new Pen(new SolidColorBrush(Color.Parse("#9C7434")), 2);
    private static readonly IPen Off = new Pen(new SolidColorBrush(Color.Parse("#C0392B")), 2);
    private static readonly IPen Edge = new Pen(new SolidColorBrush(Color.Parse("#E2D9C4")), 1);

    public override void Render(DrawingContext ctx)
    {
        var r = new Rect(Bounds.Size);
        var clip = new RoundedRect(r, 4);
        using (ctx.PushClip(clip))
        {
            ctx.DrawRectangle(White, null, r);
            const double c = 6;
            for (double y = 0; y < r.Height; y += c)
                for (double x = 0; x < r.Width; x += c)
                    if (((int)(x / c) + (int)(y / c)) % 2 == 1)
                        ctx.DrawRectangle(Check, null, new Rect(x, y, Math.Min(c, r.Width - x), Math.Min(c, r.Height - y)));
            if (_bmp is not null) ctx.DrawImage(_bmp, new Rect(0, 0, _bmp.PixelSize.Width, _bmp.PixelSize.Height), r);
        }
        var editing = _vm is { } v && (IsMask ? v.Layer.EditMask : (v.Active && !v.Layer.EditMask && v.Layer.Mask is not null));
        ctx.DrawRectangle(null, editing ? Sel : Edge, r, 4, 4);
        if (IsMask && _layer is { MaskEnabled: false }) ctx.DrawLine(Off, new Point(2, 2), new Point(r.Width - 2, r.Height - 2));
    }
}

/// <summary>Dock «Livelli»: layout in AXAML; modalità di fusione, opacità, blocchi, elenco con miniature, occhio, rinomina, menu e trascinamento.</summary>
public sealed partial class LayersPanel : UserControl
{
    private readonly ImageDoc _doc;
    private readonly HashSet<Layer> _collapsed = new();
    private readonly HashSet<Layer> _collapsedFx = new();
    private readonly HashSet<(Layer, int)> _offFx = new();
    private static readonly string[] FxKeys = ["img.style.dropshadow", "img.style.innershadow", "img.style.outerglow", "img.style.innerglow", "img.style.bevel", "img.style.satin", "img.style.overlay", "img.style.gradient", "img.style.patternov", "img.style.stroke"];

    private static int FirstEffect(Layer l) => l.Style is null ? 0 : Math.Max(0, Array.FindIndex(l.Style.All.ToArray(), e => e.Enabled));
    private string _signature = "";
    private bool _syncing;
    private int _dragFrom = -1;
    private Point _dragStart;
    private bool _dragging;

    /// <summary>Chiede alla vista di aprire il dialogo degli stili del livello attivo.</summary>
    public Action<int>? StyleRequested { get; set; }
    /// <summary>Nuovo livello di regolazione (id operazione) / modifica di uno esistente.</summary>
    public Action<string>? AdjustLayerRequested { get; set; }
    public Action<Layer>? AdjustEditRequested { get; set; }

    /// <summary>Solo per l'anteprima del designer.</summary>
    public LayersPanel() : this(new ImageDoc(64, 64, true)) { }

    public LayersPanel(ImageDoc doc)
    {
        InitializeComponent();
        _doc = doc;

        foreach (var m in Enum.GetValues<BlendMode>())
            BlendBox.Items.Add(new ComboBoxItem { Content = Stilo.Office.Core.Loc.T("img.blend." + m), Tag = m });
        BlendBox.SelectionChanged += (_, _) =>
        {
            if (_syncing || BlendBox.SelectedItem is not ComboBoxItem { Tag: BlendMode m }) return;
            _doc.SetBlendMode(_doc.Active, m);
        };
        OpacitySlider.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty || _syncing) return;
            OpacityText.Text = Math.Round(OpacitySlider.Value) + "%";
            _doc.SetOpacity(_doc.Active, OpacitySlider.Value / 100);
        };
        OpacitySlider.AddHandler(PointerReleasedEvent, (_, _) => _doc.EndGesture(), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
        Refresh();
    }

    /// <summary>Aggiorna il pannello: ricostruisce l'elenco solo se la struttura è cambiata, altrimenti le miniature.</summary>
    public void Refresh()
    {
        var layer = _doc.Active;
        var sig = string.Join("|", _doc.Layers.Select(l => $"{l.Name}{(l.Visible ? '+' : '-')}{(l.LockAll ? 'L' : 'u')}{(l.LockTransparency ? 'T' : 't')}{(l.Style is { IsEmpty: false } ? 'f' : '-')}{l.Depth}{(l.IsGroup ? 'g' : 'l')}{(_collapsed.Contains(l) ? 'c' : 'o')}{(_offFx.Any(o => o.Item1 == l) ? 'x' : '-')}{(l.Mask is null ? 'n' : l.MaskEnabled ? 'm' : 'd')}{(l.EditMask ? 'E' : 'e')}")) + "#" + _doc.ActiveIndex + "S" + string.Concat(_doc.SelectedLayers.Select(s => _doc.Layers.IndexOf(s) + ","));
        _syncing = true;
        BlendBox.SelectedIndex = (int)layer.Mode;
        OpacitySlider.Value = layer.Opacity * 100;
        OpacityText.Text = Math.Round(layer.Opacity * 100) + "%";
        LockAlphaBtn.Classes.Set("active", layer.LockTransparency);
        LockAllBtn.Classes.Set("active", layer.LockAll);
        _syncing = false;

        if (sig == _signature) { LayerThumb.Notify(layer); return; }
        _signature = sig;
        var items = new List<object>();
        var hideBelow = int.MaxValue;   // profondità sotto cui le righe sono nascoste da un gruppo chiuso
        for (var i = _doc.Layers.Count - 1; i >= 0; i--)
        {
            var l = _doc.Layers[i];
            if (l.Depth > hideBelow) continue;
            hideBelow = int.MaxValue;
            items.Add(new LayerVm(l, i, i == _doc.ActiveIndex, _collapsed.Contains(l)) { Selected = _doc.SelectedLayers.Contains(l) });
            if (l.IsGroup && _collapsed.Contains(l)) hideBelow = l.Depth;
            if (l.Style is { IsEmpty: false } st && !l.IsGroup && !_collapsedFx.Contains(l))
            {
                items.Add(new EffectRowVm(l, -1, Stilo.Office.Core.Loc.T("img.style.effects"), true, true));
                var all = st.All.ToArray();
                for (var k = 0; k < all.Length; k++)
                    if (all[k].Enabled || _offFx.Contains((l, k)))
                        items.Add(new EffectRowVm(l, k, Stilo.Office.Core.Loc.T(FxKeys[k]), false, all[k].Enabled));
            }
        }
        LayerList.ItemsSource = items;
    }

    private static LayerVm? Vm(object? sender) => (sender as StyledElement)?.DataContext as LayerVm;

    // ── Azioni del piede ─────────────────────────────────────────────────────
    private void OnLockAlpha(object? s, RoutedEventArgs e) => _doc.SetLockTransparency(_doc.Active, !_doc.Active.LockTransparency);
    private void OnLockAll(object? s, RoutedEventArgs e) => _doc.SetLockAll(_doc.Active, !_doc.Active.LockAll);
    private void OnAdd(object? s, RoutedEventArgs e) => _doc.AddLayer();
    private void OnDup(object? s, RoutedEventArgs e) => _doc.DuplicateLayer();
    private void OnGroup(object? s, RoutedEventArgs e) => GroupSelected();
    private void OnUngroup(object? s, RoutedEventArgs e) => _doc.Ungroup();
    public void GroupSelected()
    {
        var sel = _doc.SelectedLayers.Count > 0 ? _doc.SelectedLayers.Append(_doc.Active).Distinct().ToList() : null;
        _doc.GroupLayers(sel, Loc.T("img.layer.group.name") + " " + (_doc.Layers.Count(l => l.IsGroup) + 1));
    }
    private void OnMerge(object? s, RoutedEventArgs e) => _doc.MergeDown();
    private void OnDelete(object? s, RoutedEventArgs e) => _doc.DeleteLayer();
    private void OnStyle(object? s, RoutedEventArgs e) { }

    private void OnLayerFx(object? sender, RoutedEventArgs e)
    {
        if (Vm(sender) is { } vm) { _doc.ActiveIndex = vm.Index; StyleRequested?.Invoke(FirstEffect(_doc.Active)); }
        e.Handled = true;
    }

    private void OnLayerLock(object? sender, RoutedEventArgs e)
    {
        if (Vm(sender) is { } vm) { _doc.ActiveIndex = vm.Index; _doc.SetLockAll(vm.Layer, !vm.Layer.LockAll); }
        e.Handled = true;
    }

    private static EffectRowVm? Fx(object? sender) => (sender as StyledElement)?.DataContext as EffectRowVm;

    private void OnFxEye(object? sender, RoutedEventArgs e)
    {
        if (Fx(sender) is { IsEffect: true } row && row.Layer.Style is { } st)
        {
            var clone = st.Clone();
            var fx = clone.All.ElementAt(row.Index);
            fx.Enabled = !row.On;
            if (fx.Enabled) _offFx.Remove((row.Layer, row.Index)); else _offFx.Add((row.Layer, row.Index));
            _doc.SetStyle(row.Layer, clone);
            _signature = "";
            Refresh();
        }
        e.Handled = true;
    }

    private void OnFxRowPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Fx(sender) is not { } row) return;
        if (e.Source is Control c && c.FindAncestorOfType<Button>() is not null) return;
        _doc.ActiveIndex = _doc.Layers.IndexOf(row.Layer);
        if (e.ClickCount == 2) StyleRequested?.Invoke(row.IsHeader ? FirstEffect(row.Layer) : row.Index);
    }

    private void OnFxMenu(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string t } && int.TryParse(t, out var idx)) StyleRequested?.Invoke(idx);
    }

    private void OnChevron(object? sender, RoutedEventArgs e)
    {
        if (Vm(sender) is { } vm && !_collapsed.Remove(vm.Layer)) _collapsed.Add(vm.Layer);
        _signature = "";
        Refresh();
        e.Handled = true;
    }

    private void OnEye(object? sender, RoutedEventArgs e)
    {
        if (Vm(sender) is { } vm) _doc.SetVisible(vm.Layer, !vm.Layer.Visible);
        e.Handled = true;
    }

    // ── Maschere di livello ──────────────────────────────────────────────────
    private static MenuItem MaskItem(string key, Action act, bool enabled = true, bool check = false)
    {
        var mi = new MenuItem { Header = Loc.T(key), IsEnabled = enabled };
        if (check) mi.Icon = new TextBlock { Text = "✓" };
        mi.Click += (_, _) => act();
        return mi;
    }

    /// <summary>Riempie il menu «Maschera» in base al livello attivo (nuova maschera, elimina, applica, inverti…).</summary>
    private void FillMaskMenu(Avalonia.Controls.ItemCollection items)
    {
        var l = _doc.Active; var has = l.Mask is not null; var sel = _doc.HasSelection;
        items.Add(MaskItem("img.mask.reveal", () => _doc.AddMask(l, MaskKind.RevealAll)));
        items.Add(MaskItem("img.mask.hide", () => _doc.AddMask(l, MaskKind.HideAll)));
        items.Add(MaskItem("img.mask.fromsel", () => _doc.AddMask(l, MaskKind.FromSelection), sel));
        items.Add(MaskItem("img.mask.hidesel", () => _doc.AddMask(l, MaskKind.HideSelection), sel));
        items.Add(MaskItem("img.mask.fromalpha", () => _doc.AddMask(l, MaskKind.FromTransparency)));
        items.Add(new Separator());
        items.Add(MaskItem("img.mask.edit", () => _doc.SetEditMask(l, !l.EditMask), has, l.EditMask));
        items.Add(MaskItem(l.MaskEnabled ? "img.mask.disable" : "img.mask.enable", () => _doc.SetMaskEnabled(l, !l.MaskEnabled), has));
        items.Add(MaskItem("img.mask.view", () => _doc.SetViewMask(l, !l.ViewMask), has, l.ViewMask));
        items.Add(new Separator());
        items.Add(MaskItem("img.mask.invert", () => _doc.InvertMask(l), has));
        items.Add(MaskItem("img.mask.fillwhite", () => _doc.FillMask(l, 255), has));
        items.Add(MaskItem("img.mask.fillblack", () => _doc.FillMask(l, 0), has));
        var feather = new MenuItem { Header = Loc.T("img.mask.feather"), IsEnabled = has };
        foreach (var r in new[] { 2, 5, 10, 20 }) { var px = r; feather.Items.Add(MaskItem("img.mask.feather", () => _doc.FeatherMask(l, px))); ((MenuItem)feather.Items[^1]!).Header = px + " px"; }
        items.Add(feather);
        items.Add(MaskItem("img.mask.tosel", () => _doc.MaskToSelection(l), has));
        items.Add(new Separator());
        items.Add(MaskItem("img.mask.apply", () => _doc.ApplyMask(l), has));
        items.Add(MaskItem("img.mask.delete", () => _doc.DeleteMask(l), has));
    }

    private void OnAdjFlyoutOpening(object? sender, EventArgs e)
    {
        if (sender is not MenuFlyout f || f.Items.Count > 0) return;
        foreach (var g in new[] { AdjustGroup.Tone, AdjustGroup.Color })
        {
            if (f.Items.Count > 0) f.Items.Add(new Separator());
            foreach (var op in AdjustOps.All.Where(o => o.Group == g && o.Id is not ("auto-contrast" or "auto-levels")))
            {
                var id = op.Id; var mi = new MenuItem { Header = Loc.T("img.adj." + id) };
                mi.Click += (_, _) => AdjustLayerRequested?.Invoke(id);
                f.Items.Add(mi);
            }
        }
    }

    private void OnMaskFlyoutOpening(object? sender, EventArgs e)
    {
        if (sender is MenuFlyout f) { f.Items.Clear(); FillMaskMenu(f.Items); }
    }

    // ── Menu contestuale ─────────────────────────────────────────────────────
    private void OnMenuOpening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (sender is not ContextMenu { PlacementTarget.DataContext: LayerVm vm } menu) return;
        _doc.ActiveIndex = vm.Index;
        foreach (var mi in menu.Items.OfType<MenuItem>().Where(m => (m.Tag as string) == "styleclear")) mi.IsVisible = vm.HasFx;
        foreach (var mi in menu.Items.OfType<MenuItem>().Where(m => (m.Tag as string) == "adjedit")) mi.IsVisible = vm.IsAdjust;
        foreach (var mi in menu.Items.OfType<MenuItem>().Where(m => (m.Tag as string) == "maskmenu")) { mi.Items.Clear(); FillMaskMenu(mi.Items); }
    }

    private void OnLayerMenu(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string cmd, Parent: ContextMenu { PlacementTarget.DataContext: LayerVm vm } }) return;
        var layer = vm.Layer;
        _doc.ActiveIndex = vm.Index;
        switch (cmd)
        {
            case "style": StyleRequested?.Invoke(FirstEffect(_doc.Active)); break;
            case "adjedit": AdjustEditRequested?.Invoke(layer); break;
            case "styleclear": _doc.SetStyle(layer, null); break;
            case "lockalpha": _doc.SetLockTransparency(layer, !layer.LockTransparency); break;
            case "lockall": _doc.SetLockAll(layer, !layer.LockAll); break;
            case "vis": _doc.SetVisible(layer, !layer.Visible); break;
            case "rename": Dispatcher.UIThread.Post(() => BeginRename(vm)); break;
            case "dup": _doc.DuplicateLayer(); break;
            case "copy": _doc.CopyLayer(); break;
            case "paste": _doc.PasteLayer(); break;
            case "clear": _doc.ClearLayer(); break;
            case "fliph": _doc.FlipLayer(true); break;
            case "flipv": _doc.FlipLayer(false); break;
            case "mergedown": _doc.MergeDown(); break;
            case "mergevisible": _doc.MergeVisible(); break;
            case "flatten": _doc.FlattenImage(); break;
            case "group": GroupSelected(); break;
            case "ungroup": _doc.Ungroup(); break;
            case "delete": _doc.DeleteLayer(); break;
        }
    }

    // ── Selezione, trascinamento, rinomina ───────────────────────────────────
    private void OnRowPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Vm(sender) is not { } vm) return;
        if (e.Source is Control c && (c.FindAncestorOfType<Button>() is not null || c is TextBox || c.FindAncestorOfType<TextBox>() is not null)) return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { _doc.ActiveIndex = vm.Index; return; }
        if (e.ClickCount == 2 && vm.IsAdjust) { _doc.ActiveIndex = vm.Index; AdjustEditRequested?.Invoke(vm.Layer); return; }
        if (e.ClickCount == 2) { BeginRename(vm); return; }
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            if (_doc.SelectedLayers.Count == 0) _doc.SelectedLayers.Add(_doc.Active);
            if (!_doc.SelectedLayers.Remove(vm.Layer)) _doc.SelectedLayers.Add(vm.Layer);
            Refresh(); return;
        }
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            int a = _doc.ActiveIndex, b = vm.Index; _doc.SelectedLayers.Clear();
            for (var k = Math.Min(a, b); k <= Math.Max(a, b); k++) _doc.SelectedLayers.Add(_doc.Layers[k]);
            Refresh(); return;
        }
        if (_doc.SelectedLayers.Count > 0) { _doc.SelectedLayers.Clear(); Refresh(); }
        var wasMask = vm.Layer.EditMask;
        _doc.ActiveIndex = vm.Index;
        if (e.Source is LayerThumb { IsMask: true })
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) _doc.SetMaskEnabled(vm.Layer, !vm.Layer.MaskEnabled);
            else if (e.KeyModifiers.HasFlag(KeyModifiers.Alt)) _doc.SetViewMask(vm.Layer, !vm.Layer.ViewMask);
            else _doc.SetEditMask(vm.Layer, true);
        }
        else if (e.Source is LayerThumb || (!wasMask && _doc.Layers.Any(l => l.EditMask))) _doc.SetEditMask(vm.Layer, false);
        _doc.ActiveIndex = vm.Index;
        _dragFrom = vm.Index; _dragStart = e.GetPosition(LayerList); _dragging = false;
    }

    private void OnRowMoved(object? sender, PointerEventArgs e)
    {
        if (_dragFrom >= 0 && Math.Abs(e.GetPosition(LayerList).Y - _dragStart.Y) > 8) _dragging = true;
    }

    private void OnRowReleased(object? sender, PointerReleasedEventArgs e)
    {
        var from = _dragFrom; _dragFrom = -1;
        if (!_dragging || from < 0) return;
        _dragging = false;
        // La riga sotto il puntatore dà la posizione di destinazione (l'elenco è in ordine inverso).
        var y = e.GetPosition(LayerList).Y;
        var slot = 0; double acc = 0;
        if (LayerList.ItemsPanelRoot is Panel panel)
            foreach (var child in panel.Children)
            {
                acc += child.Bounds.Height + 3;
                if (y < acc) break;
                slot++;
            }
        _doc.MoveLayerReparent(from, _doc.Layers.Count - 1 - Math.Clamp(slot, 0, _doc.Layers.Count - 1));
    }

    private void BeginRename(LayerVm vm)
    {
        vm.Editing = true;
        Dispatcher.UIThread.Post(() =>
        {
            var box = LayerList.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(t => ReferenceEquals(t.DataContext, vm));
            box?.Focus();
            box?.SelectAll();
        }, DispatcherPriority.Background);
    }

    private void EndRename(LayerVm vm, bool commit)
    {
        if (!vm.Editing) return;
        vm.Editing = false;
        if (commit) _doc.RenameLayer(vm.Layer, vm.Name);
        _signature = "";
        Refresh();
    }

    private void OnRenameKey(object? sender, KeyEventArgs e)
    {
        if (Vm(sender) is not { } vm) return;
        if (e.Key == Key.Enter) { EndRename(vm, true); e.Handled = true; }
        else if (e.Key == Key.Escape) { vm.Name = vm.Layer.Name; EndRename(vm, false); e.Handled = true; }
    }

    private void OnRenameLost(object? sender, RoutedEventArgs e)
    {
        if (Vm(sender) is { } vm) EndRename(vm, true);
    }
}

public sealed partial class LayersPanel
{
    /// <summary>Livelli su cui agiscono Allinea/Distribuisci/Elimina: la selezione multipla, altrimenti il livello attivo.</summary>
    private List<int> TargetIndices()
    {
        var sel = _doc.SelectedLayers.Select(l => _doc.Layers.IndexOf(l)).Where(i => i >= 0).ToList();
        if (!sel.Contains(_doc.ActiveIndex) && sel.Count > 0 && _doc.SelectedLayers.Count == 0) sel.Add(_doc.ActiveIndex);
        return sel.Count > 0 ? sel : [_doc.ActiveIndex];
    }

    private void OnAlignFlyoutOpening(object? sender, EventArgs e)
    {
        if (sender is not MenuFlyout f) return;
        f.Items.Clear();
        void Add(string key, Action act) { var mi = new MenuItem { Header = Stilo.Office.Core.Loc.T(key) }; mi.Click += (_, _) => act(); f.Items.Add(mi); }
        if (ImageDoc.ReadShape(_doc.Active) is not null && TopLevel.GetTopLevel(this) is Window sw) { Add("img.shape.edit", () => _ = ExtraDialogs.EditShapeAsync(sw, _doc, _doc.Active)); Add("img.shape.editpath", () => _doc.ShapeToPath(_doc.Active)); f.Items.Add(new Separator()); }
        if (_doc.Active.GradientSpec is not null && TopLevel.GetTopLevel(this) is Window gw2) { Add("img.grad.edit", () => _ = ExtraDialogs.GradientAsync(gw2, _doc, _doc.Active, (0, 0, 0), (255, 255, 255))); f.Items.Add(new Separator()); }
        if (ImageDoc.ReadFill(_doc.Active) is not null && TopLevel.GetTopLevel(this) is Window fw) { Add("img.fill.edit", () => _ = ExtraDialogs.EditFillAsync(fw, _doc, _doc.Active)); f.Items.Add(new Separator()); }
        Add("img.align.left", () => _doc.AlignLayers(TargetIndices(), AlignEdge.Left));
        Add("img.align.hcenter", () => _doc.AlignLayers(TargetIndices(), AlignEdge.HCenter));
        Add("img.align.right", () => _doc.AlignLayers(TargetIndices(), AlignEdge.Right));
        f.Items.Add(new Separator());
        Add("img.align.top", () => _doc.AlignLayers(TargetIndices(), AlignEdge.Top));
        Add("img.align.vcenter", () => _doc.AlignLayers(TargetIndices(), AlignEdge.VCenter));
        Add("img.align.bottom", () => _doc.AlignLayers(TargetIndices(), AlignEdge.Bottom));
        f.Items.Add(new Separator());
        Add("img.align.disth", () => _doc.DistributeLayers(TargetIndices(), true));
        Add("img.align.distv", () => _doc.DistributeLayers(TargetIndices(), false));
        f.Items.Add(new Separator());
        f.Items.Add(new Separator());
        Add("img.link.link", () => _doc.LinkLayers(TargetIndices()));
        Add("img.link.unlink", () => _doc.UnlinkLayers(TargetIndices()));
        f.Items.Add(new Separator());
        if (TopLevel.GetTopLevel(this) is Window cw)
            Add("img.comp.save", async () => { var n = await ExtraDialogs.AskTextAsync(cw, Stilo.Office.Core.Loc.T("img.comp.save"), Stilo.Office.Core.Loc.T("img.comp.name"), string.Format(Stilo.Office.Core.Loc.T("img.comp.default"), _doc.Comps.Count + 1)); if (n is not null) _doc.SaveComp(n); });
        foreach (var c in _doc.Comps.ToList())
        {
            var cn = c.Name;
            var ap = new MenuItem { Header = string.Format(Stilo.Office.Core.Loc.T("img.comp.apply"), cn) }; ap.Click += (_, _) => _doc.ApplyComp(cn); f.Items.Add(ap);
            var dl = new MenuItem { Header = string.Format(Stilo.Office.Core.Loc.T("img.comp.delete"), cn) }; dl.Click += (_, _) => _doc.DeleteComp(cn); f.Items.Add(dl);
        }
        f.Items.Add(new Separator());
        Add("img.layer.delsel", () => { _doc.DeleteLayers(TargetIndices()); _doc.SelectedLayers.Clear(); });
    }
}
