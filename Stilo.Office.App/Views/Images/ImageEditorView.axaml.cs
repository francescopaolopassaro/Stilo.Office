using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;
using SelectionMode = Stilo.Office.Images.Engine.SelectionMode;

namespace Stilo.Office.App.Views.Images;

/// <summary>
/// Editor immagini nativo (tema crema e oro). Il layout è in <c>ImageEditorView.axaml</c>; qui c'è solo la logica di interfaccia:
/// ogni operazione sull'immagine vive nella libreria Stilo.Office.Images (<see cref="ImageDoc"/>, <see cref="ToolController"/>, <see cref="Adjustments"/>).
/// </summary>
public sealed partial class ImageEditorView : UserControl
{
    private readonly ImageDoc _doc;
    private readonly ToolController _tools;
    private readonly ColorPanel _color;
    private readonly LayersPanel _layers;
    private string _historySig = "";

    /// <summary>Il documento è stato modificato (la tab mostra il punto di «non salvato»).</summary>
    public event Action? DocumentModified;

    public ImageDoc Document => _doc;

    /// <summary>Solo per l'anteprima del designer.</summary>
    public ImageEditorView() : this(new ImageDoc(64, 64, true)) { }

    private readonly InfoPanel _info;

    public ImageEditorView(ImageDoc doc)
    {
        InitializeComponent();
        _doc = doc;
        _tools = new ToolController(doc);
        Canvas.Attach(doc, _tools);

        _color = new ColorPanel(_tools);
        _layers = new LayersPanel(doc) { StyleRequested = i => StyleAsync(i), AdjustLayerRequested = id => _ = NewAdjustLayerAsync(id), AdjustEditRequested = l => _ = EditAdjustAsync(l, false) };
        ColorHost.Content = _color;
        LayersHost.Content = _layers;
        _info = new InfoPanel(doc);
        InfoHost.Content = _info;
        Canvas.PointerImagePosition += (x, y) => _info.ShowCursor(x, y);
        NavHost.Content = new NavigatorPanel(doc, Canvas);
        InitFillPattern();
        ImagePrefs.Current.Apply(); ApplyPrefsToView();
        VisualCombos.Shapes(ShapeKindBox); VisualCombos.LineStyles(BorderStyleBox); VisualCombos.Fonts(FontOpt);
        PathsHost.Content = _pathsPanel = new PathsPanel(doc, () => _tools.Color, () => _tools.Size, () => _penPath, p => { _penPath = p; _penSub = p?.Subpaths.LastOrDefault(s => !s.Closed); _penSel = null; RefreshPenCombo(); Canvas.InvalidateVisual(); });

        // Slider della barra opzioni → strumenti
        SizeOpt.Value = _tools.Size; HardnessOpt.Value = _tools.Hardness * 100; OpacityOpt.Value = _tools.Opacity * 100; ToleranceOpt.Value = _tools.FillTolerance;
        SizeOpt.ValueChanged += v => _tools.Size = v;
        HardnessOpt.ValueChanged += v => _tools.Hardness = v / 100;
        OpacityOpt.ValueChanged += v => _tools.Opacity = v / 100;
        ToleranceOpt.ValueChanged += v => _tools.FillTolerance = (int)v;
        ContiguousOpt.IsCheckedChanged += (_, _) => _tools.WandContiguous = ContiguousOpt.IsChecked == true;
        AllLayersOpt.IsCheckedChanged += (_, _) => _tools.WandAllLayers = AllLayersOpt.IsChecked == true;

        InitTextOptions();
        InitRetouch();
        InitSelect();
        BuildAdjustMenus();

        _doc.Modified += () => DocumentModified?.Invoke();
        _doc.Changed += OnDocChanged;
        Canvas.PointerImagePosition += UpdateStatus;
        Canvas.ViewChanged += () => ZoomText.Text = $"{Math.Round(Canvas.Zoom * 100)}%";
        _tools.ColorPicked += _ => { _color.Sync(); if (!_tools.PickSecondary) SelectTool(ToolKind.Brush); };

        SelectTool(ToolKind.Brush);
        OnDocChanged();
        ZoomText.Text = "100%";
        KeyUp += (_, e) => _lastModifiers = e.KeyModifiers;
        Canvas.PointerPressed += (_, e) => _lastModifiers = e.KeyModifiers;
        Canvas.PointerMoved += (_, e) => _lastModifiers = e.KeyModifiers;
        Canvas.PointerReleased += (_, e) => _lastModifiers = e.KeyModifiers;
    }

    // ── Menu e comandi ───────────────────────────────────────────────────────

    /// <summary>Regola e Filtri sono generati dal catalogo del motore: aggiungere un'operazione lì la fa comparire qui.</summary>
    private void BuildAdjustMenus()
    {
        void Fill(MenuItem menu, params AdjustGroup[] groups)
        {
            var first = true;
            foreach (var g in groups)
            {
                if (!first) menu.Items.Add(new Separator());
                first = false;
                foreach (var op in AdjustOps.All.Where(o => o.Group == g))
                {
                    var item = new MenuItem { Header = Loc.T("img.adj." + op.Id) + (op.Params.Length > 0 ? "…" : "") };
                    var captured = op;
                    item.Click += (_, _) => RunAdjust(captured);
                    menu.Items.Add(item);
                }
            }
        }
        Fill(AdjustMenu, AdjustGroup.Tone, AdjustGroup.Color);
        SmartFiltMenu.SubmenuOpened += (_, _) =>
        {
            SmartFiltMenu.Items.Clear();
            var ids = _doc.SmartFilterIds;
            for (var i = 0; i < ids.Count; i++) { var n = i; var mi = new MenuItem { Header = Loc.T("img.adj." + ids[i]) + "  ✕" }; mi.Click += (_, _) => _doc.RemoveSmartFilter(n); SmartFiltMenu.Items.Add(mi); }
            if (ids.Count == 0) SmartFiltMenu.Items.Add(new MenuItem { Header = Loc.T("img.smart.nofilters"), IsEnabled = false });
        };
        SelLoadMenu.SubmenuOpened += (_, _) =>
        {
            SelLoadMenu.Items.Clear();
            foreach (var n in _doc.SavedSelections.ToList()) { var name = n; var mi = new MenuItem { Header = name }; mi.Click += (_, _) => _doc.LoadSelection(name, SelectionMode.Replace); SelLoadMenu.Items.Add(mi); }
            if (SelLoadMenu.Items.Count == 0) SelLoadMenu.Items.Add(new MenuItem { Header = Loc.T("img.sel.none"), IsEnabled = false });
        };
        foreach (var g in new[] { AdjustGroup.Tone, AdjustGroup.Color })
        {
            if (AdjLayerMenu.Items.Count > 0) AdjLayerMenu.Items.Add(new Separator());
            foreach (var op in AdjustOps.All.Where(o => o.Group == g && o.Id is not ("auto-contrast" or "auto-levels")))
            {
                var id = op.Id; var mi = new MenuItem { Header = Loc.T("img.adj." + id) };
                mi.Click += (_, _) => _ = NewAdjustLayerAsync(id);
                AdjLayerMenu.Items.Add(mi);
            }
        }
        var gmi = new MenuItem { Header = Loc.T("img.grad.new") }; gmi.Click += (_, _) => { if (TopLevel.GetTopLevel(this) is Window gw) _ = ExtraDialogs.GradientAsync(gw, _doc, null, _tools.Color, _tools.BackgroundColor); }; AdjLayerMenu.Items.Add(new Separator()); AdjLayerMenu.Items.Add(gmi);
        foreach (var (fk, fid) in new[] { ("solid", "img.fill.solid"), ("linear", "img.fill.linear"), ("radial", "img.fill.radial"), ("pattern", "img.fill.pattern") })
        {
            var kind = fk; var mi = new MenuItem { Header = Loc.T(fid) }; mi.Click += (_, _) => _doc.AddEditableFill(kind, _tools.Color, _tools.BackgroundColor);
            if (fk == "solid") AdjLayerMenu.Items.Add(new Separator());
            AdjLayerMenu.Items.Add(mi);
        }
        Fill(FilterMenu, AdjustGroup.Effect);
        var liq = new MenuItem { Header = Loc.T("img.liquify") + "…" }; liq.Click += (_, _) => _ = LiquifyAsync(); FilterMenu.Items.Insert(0, liq); FilterMenu.Items.Insert(1, new Separator());
    }

    private void OnUndo(object? s, RoutedEventArgs e) => _doc.Undo();
    private void OnRedo(object? s, RoutedEventArgs e) => _doc.Redo();
    private void OnZoomIn(object? s, RoutedEventArgs e) => Canvas.ZoomBy(1.25);
    private void OnZoomOut(object? s, RoutedEventArgs e) => Canvas.ZoomBy(1 / 1.25);
    private void OnZoomFit(object? s, RoutedEventArgs e) => Canvas.FitToView();
    private void OnZoomActual(object? s, RoutedEventArgs e) => Canvas.ActualSize();
    private void OnStyle(object? s, RoutedEventArgs e) => StyleAsync();

    private void OnMenu(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string cmd }) return;
        var fg = _tools.Color; var bg = _tools.BackgroundColor;
        switch (cmd)
        {
            case string t when t.StartsWith("selmod:"):
            {
                var parts = t.Split(':'); _doc.ModifySelection(Enum.Parse<SelectionModify>(parts[1]), int.Parse(parts[2])); break;
            }
            case string t when t.StartsWith("selgrow:"): _doc.GrowSelection(int.Parse(t[8..])); break;
            case string t when t.StartsWith("selsimilar:"): _doc.SelectSimilar(int.Parse(t[11..])); break;
            case string t when t.StartsWith("selrange:"): _doc.SelectColorRange(fg.r, fg.g, fg.b, int.Parse(t[9..]) * 2, SelectionMode.Replace); break;
            case string t when t.StartsWith("rulerunit:"): Canvas.RulerUnit = int.Parse(t[10..]); Canvas.ShowRulers = true; Canvas.InvalidateVisual(); break;
            case "viewrulers": Canvas.ShowRulers = ((MenuItem)sender).IsChecked; Canvas.InvalidateVisual(); break;
            case "viewgrid": Canvas.ShowGrid = ((MenuItem)sender).IsChecked; Canvas.InvalidateVisual(); break;
            case "viewsnap": Canvas.SnapToGuides = ((MenuItem)sender).IsChecked; break;
            case "guideh": Canvas.Guides.Add((true, _doc.Height / 2.0)); Canvas.InvalidateVisual(); break;
            case "guidev": Canvas.Guides.Add((false, _doc.Width / 2.0)); Canvas.InvalidateVisual(); break;
            case "guideclear": Canvas.Guides.Clear(); Canvas.InvalidateVisual(); break;
            case "selpath": { var np = _doc.SelectionToPath(); if (np is null) { StatusText.Text = Loc.T("img.path.nosel"); break; } np.Name = Loc.T("img.path.work"); _doc.Paths.Add(np); ActivatePen(np); break; }
            case "selsubject": _doc.SelectSubject(); break;
            case "selsky": _doc.SelectSky(); break;
            case "sellayer": _doc.SelectLayerPixels(SelectionMode.Replace); break;
            case "selsave": _doc.SaveSelection(Loc.T("img.sel.saved") + " " + (_doc.SavedSelections.Count + 1)); break;
            case string t when t.StartsWith("chsel:"): _doc.SelectFromChannel(int.Parse(t[6..]), SelectionMode.Replace); break;
            case string t when t.StartsWith("chlayer:"): _doc.ChannelToLayer(int.Parse(t[8..])); break;
            case string t when t.StartsWith("chswap:"): { var q = t.Split(':'); _doc.SwapChannels(int.Parse(q[1]), int.Parse(q[2])); break; }
            case "chlumalpha": _doc.LuminosityToAlpha(); break;
            case "clip": _doc.ToggleClip(_doc.Active); break;
            case "cafill": if (!_doc.ContentAwareFill()) StatusText.Text = Loc.T("img.cafill.fail"); break;
            case "liquify": _ = LiquifyAsync(); break;
            case "smartconv": if (!_doc.ConvertToSmart()) StatusText.Text = Loc.T("img.smart.fail"); break;
            case "removebg": if (_doc.Active.LockAll || _doc.Active.IsGroup) { StatusText.Text = Loc.T("img.removebg.fail"); break; } _doc.RemoveBackground(_tools.FillTolerance <= 1 ? 28 : _tools.FillTolerance); StatusText.Text = Loc.T("img.removebg.done"); break;
            case "smartras": if (!_doc.RasterizeSmart()) StatusText.Text = Loc.T("img.smart.fail"); break;
            case "cas": if (TopLevel.GetTopLevel(this) is Window cw1) _ = ExtraDialogs.ContentScaleAsync(cw1, _doc); break;
            case "straighten": if (TopLevel.GetTopLevel(this) is Window sw1) _ = ExtraDialogs.StraightenAsync(sw1, _doc); break;
            case "matchcolor": if (TopLevel.GetTopLevel(this) is Window mw1) _ = ExtraDialogs.MatchColorAsync(mw1, _doc); break;
            case "decon": if (TopLevel.GetTopLevel(this) is Window dw1) _ = ExtraDialogs.DecontaminateAsync(dw1, _doc); break;
            case "prefs": if (TopLevel.GetTopLevel(this) is Window pw2) { _ = PrefsThenApplyAsync(pw2); } break;
            case "webexport": if (TopLevel.GetTopLevel(this) is Window wx) _ = ExtraDialogs.WebExportAsync(wx, _doc); break;
            case "batch": if (TopLevel.GetTopLevel(this) is Window wb) _ = ExtraDialogs.BatchAsync(wb); break;
            case "print": if (TopLevel.GetTopLevel(this) is Window pw) _ = new PrintImageWindow(_doc).ShowDialog<bool>(pw); break;
            case "group": _layers.GroupSelected(); break;
            case "ungroup": _doc.Ungroup(); break;
            case "quickmask": ToggleQuickMask(); break;
            case "refine": if (!_doc.HasSelection) StatusText.Text = Loc.T("img.sel.need"); else if (TopLevel.GetTopLevel(this) is Window rw) _ = new RefineEdgeWindow(_doc).ShowDialog<bool>(rw); break;
            case "seltransform": if (!_doc.HasSelection) StatusText.Text = Loc.T("img.sel.need"); else if (TopLevel.GetTopLevel(this) is Window sw) _ = new SelTransformWindow(_doc).ShowDialog<bool>(sw); break;
            case "transform": StartFreeTransform(); break;
            case "transformnum": RunAdjust(AdjustOps.Find("transform")!); break;
            case "undo": _doc.Undo(); break;
            case "redo": _doc.Redo(); break;
            case "cut": _ = CopyAsync(false, true); break;
            case "copy": _ = CopyAsync(false, false); break;
            case "copymerged": _ = CopyAsync(true, false); break;
            case "paste": _ = PasteAsync(); break;
            case "clear": _doc.ClearSelectionPixels(); break;
            case "fillfg": _doc.FillSelection(fg.r, fg.g, fg.b); break;
            case "fillbg": _doc.FillSelection(bg.r, bg.g, bg.b); break;
            case "rotcw": Adjustments.Transform(_doc, ImageTransform.Rotate90); break;
            case "rotccw": Adjustments.Transform(_doc, ImageTransform.Rotate270); break;
            case "rot180": Adjustments.Transform(_doc, ImageTransform.Rotate180); break;
            case "fliph": Adjustments.Transform(_doc, ImageTransform.FlipHorizontal); break;
            case "flipv": Adjustments.Transform(_doc, ImageTransform.FlipVertical); break;
            case "resize": ResizeAsync(); break;
            case "canvas": CanvasSizeAsync(); break;
            case "crop": _doc.CropToSelection(); break;
            case "trim": _doc.TrimTransparent(); break;
            case "flatten": _doc.FlattenImage(); break;
            case "layernew": _doc.AddLayer(); break;
            case "layerdup": _doc.DuplicateLayer(); break;
            case "layerdel": _doc.DeleteLayer(); break;
            case "layercopy": _doc.CopyLayer(); break;
            case "layerpaste": _doc.PasteLayer(); break;
            case "viacopy": _doc.NewLayerFromSelection(cut: false); break;
            case "viacut": _doc.NewLayerFromSelection(cut: true); break;
            case "lflipH": _doc.FlipLayer(true); break;
            case "lflipV": _doc.FlipLayer(false); break;
            case "lclear": _doc.ClearLayer(); break;
            case "mergedown": _doc.MergeDown(); break;
            case "mergevisible": _doc.MergeVisible(); break;
            case "style": StyleAsync(); break;
            case "selall": _doc.SelectAll(); break;
            case "selnone": _doc.Deselect(); break;
            case "selinvert": _doc.InvertSelection(); break;
        }
    }

    // ── Strumenti ────────────────────────────────────────────────────────────

    private IEnumerable<Button> ToolButtons() => ToolBox.Children.OfType<Button>().Concat(ToolBoxTop.Children.OfType<Button>());

    private void OnTool(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        if (tag == "RectSelect") ActivateSelect();
        else if (tag == "Shape") ActivateShape();
        else if (tag == "Pen") ActivatePen();
        else if (tag == "Gradient") ActivateGradient();
        else if (tag == "Persp") ActivatePersp();
        else if (tag == "Warp") ActivateWarp();
        else if (tag == "Puppet") ActivatePuppet();
        else if (tag == "Text") ActivateText();
        else SelectTool(Enum.Parse<ToolKind>(tag));
    }

    /// <summary>La barra delle opzioni compare solo se lo strumento attivo ha dei campi da mostrare.</summary>
    private void RefreshOptionsBar() =>
        OptionsBar.IsVisible = OptionsPanel.Children.OfType<Control>().Any(c => c.IsVisible);

    private void SelectTool(ToolKind kind)
    {
        PenOff();
        GradOff(); PerspOff(); WarpOff(); PupOff();
        Canvas.Intercept = null; Canvas.DragDown = Canvas.DragMove = Canvas.DragUp = null; Canvas.Overlay = null;
        _textTool = false;
        CommitText();
        _selTool = false; _pts.Clear(); _selStart = _selNow = null; Canvas.BaseMode = null; Canvas.HoverMove = null;
        SelModes.IsVisible = SelFeatherOpt.IsVisible = false;
        SelectBtn.Classes.Set("active", false);
        ShowOptionGroup("txt", false); ShapeOpts.IsVisible = false;
        TextBtn.Classes.Set("active", false); ShapeBtn.Classes.Set("active", false);
        _tools.Tool = kind;
        foreach (var b in ToolButtons())
            b.Classes.Set("active", b.Tag is string t && t == kind.ToString());
        _retouchBtn?.Classes.Set("active", Retouch.IsRetouch(kind) || kind == ToolKind.HistoryBrush);
        Canvas.Cursor = new Cursor(kind == ToolKind.Pan ? StandardCursorType.Hand : StandardCursorType.Cross);
        SizeOpt.IsVisible = kind is ToolKind.HistoryBrush or ToolKind.Brush or ToolKind.Pencil or ToolKind.Eraser or ToolKind.Line or ToolKind.Clone or ToolKind.Heal or ToolKind.Smudge or ToolKind.BlurBrush or ToolKind.SharpenBrush or ToolKind.Dodge or ToolKind.Burn or ToolKind.Sponge or ToolKind.RedEye;
        HardnessOpt.IsVisible = kind is ToolKind.HistoryBrush or ToolKind.Brush or ToolKind.Eraser or ToolKind.Clone or ToolKind.Heal or ToolKind.Smudge or ToolKind.BlurBrush or ToolKind.SharpenBrush or ToolKind.Dodge or ToolKind.Burn or ToolKind.Sponge or ToolKind.RedEye;
        OpacityOpt.IsVisible = kind is not (ToolKind.MagicEraser or ToolKind.Picker or ToolKind.Pan or ToolKind.MagicWand or ToolKind.RectSelect or ToolKind.Crop or ToolKind.Move);
        if (_tipBtn is not null) _tipBtn.IsVisible = kind is ToolKind.Brush or ToolKind.Eraser or ToolKind.HistoryBrush;
        ToleranceOpt.IsVisible = kind is ToolKind.Fill or ToolKind.MagicWand or ToolKind.MagicEraser;
        if (_fillBar is not null) { _fillBar.IsVisible = kind == ToolKind.Fill; if (kind == ToolKind.Fill) RefreshFillPatternList(); }
        ContiguousOpt.IsVisible = kind is ToolKind.MagicWand or ToolKind.MagicEraser; AllLayersOpt.IsVisible = kind == ToolKind.MagicWand;
        if (_removeBgBtn is not null) _removeBgBtn.IsVisible = kind == ToolKind.MagicEraser;
        if (_presetBtn is not null) _presetBtn.IsVisible = kind == ToolKind.Brush;
        if (kind == ToolKind.MagicWand) { if (!_selReady) InitSelect(); SelModes.IsVisible = SelFeatherOpt.IsVisible = true; Canvas.BaseMode = BaseSelMode; }
        RefreshOptionsBar();
    }

    // ── Dialoghi ─────────────────────────────────────────────────────────────

    private void ToggleQuickMask()
    {
        if (_doc.QuickMaskActive) { _doc.ExitQuickMask(); StatusText.Text = Loc.T("img.quickmask.off"); }
        else { _doc.EnterQuickMask(); SelectTool(ToolKind.Brush); StatusText.Text = Loc.T("img.quickmask.on"); }
    }

    private void OnPreviewPrint(object? s, RoutedEventArgs e) { if (TopLevel.GetTopLevel(this) is Window pw) _ = new PrintImageWindow(_doc).ShowDialog<bool>(pw); }

    /// <summary>Stampa subito con le impostazioni automatiche (carta A4, orientamento migliore, adatta alla pagina).</summary>
    private void OnQuickPrint(object? s, RoutedEventArgs e)
    {
        try { PrintImageWindow.QuickPrint(_doc); StatusText.Text = Loc.T("img.print.sent"); }
        catch (Exception ex) { Report(Loc.T("img.print.fail"), ex); }
    }

    private async void RunAdjust(AdjustOp op)
    {
        if (_doc.Active.LockAll) return;
        if (op.Id == "curves") { if (TopLevel.GetTopLevel(this) is Window cw) await new CurvesWindow(_doc).ShowDialog<bool>(cw); return; }
        if (op.Params.Length == 0) { AdjustOps.ApplyDefaults(_doc, op); return; }
        if (TopLevel.GetTopLevel(this) is Window top) await new AdjustWindow(_doc, op).ShowDialog<bool>(top);
    }

    private async Task LiquifyAsync()
    {
        if (_doc.Active.LockAll || _doc.Active.IsGroup || _doc.Active.IsAdjustment) return;
        if (TopLevel.GetTopLevel(this) is Window top) await new LiquifyWindow(_doc).ShowDialog<bool>(top);
    }

    private async Task NewAdjustLayerAsync(string id)
    {
        var l = _doc.AddAdjustmentLayer(id);
        if (id == "curves" || (AdjustOps.Find(id)?.Params.Length ?? 0) > 0) await EditAdjustAsync(l, true);
    }

    private async Task EditAdjustAsync(Layer l, bool isNew)
    {
        if (TopLevel.GetTopLevel(this) is not Window top || l.AdjustId is null) return;
        var ok = l.AdjustId == "curves"
            ? await new CurvesWindow(_doc, l).ShowDialog<bool>(top)
            : await new AdjustWindow(_doc, AdjustOps.Find(l.AdjustId)!, l).ShowDialog<bool>(top);
        if (!ok && isNew) _doc.Undo();
    }

    private async void StyleAsync(int effect = 0)
    {
        if (TopLevel.GetTopLevel(this) is Window top) await new LayerStyleWindow(_doc, _doc.Active, effect).ShowDialog<bool>(top);
    }

    private async void CanvasSizeAsync()
    {
        if (TopLevel.GetTopLevel(this) is not Window top) return;
        var r = await new CanvasSizeWindow(_doc.Width, _doc.Height).ShowDialog<(int w, int h, double ax, double ay)?>(top);
        if (r is { } v) _doc.ResizeCanvas(v.w, v.h, v.ax, v.ay, _tools.BackgroundColor);
    }

    private async void ResizeAsync()
    {
        if (TopLevel.GetTopLevel(this) is not Window top) return;
        try
        {
            var dlg = new ResizeImageWindow(_doc.Width, _doc.Height, _doc.Dpi);
            var size = await dlg.ShowDialog<(int w, int h, ResampleMode mode)?>(top);
            if (size is not null) _doc.Dpi = Math.Round(dlg.Dpi, 2);
            if (size is { } s && (s.w != _doc.Width || s.h != _doc.Height)) Adjustments.Resize(_doc, Math.Clamp(s.w, 1, 30000), Math.Clamp(s.h, 1, 30000), s.mode);
        }
        catch (Exception ex) { Report(Loc.T("img.err.resize"), ex); }
    }

    // ── Tastiera ─────────────────────────────────────────────────────────────

    // Le scorciatoie arrivano dalla finestra (tunnel): funzionano qualunque controllo abbia il focus, non solo la tela.
    private TopLevel? _keyTop;
    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _keyTop = TopLevel.GetTopLevel(this); _keyTop?.AddHandler(KeyDownEvent, TopKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Avalonia.Threading.Dispatcher.UIThread.Post(() => Canvas.Focus());
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        _keyTop?.RemoveHandler(KeyDownEvent, TopKey); _keyTop = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void TopKey(object? sender, KeyEventArgs e)
    {
        if (!IsEffectivelyVisible || e.Handled) return;
        if (e.Source is TextBox or ComboBox or NumericUpDown or Avalonia.Controls.Primitives.TemplatedControl { Name: "InlineBox" }) return;
        OnKey(sender, e);
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (!IsEffectivelyVisible) return;
        _lastModifiers = e.KeyModifiers;
        if (e.Source is TextBox) return;
        if (XfKey(e.Key)) { e.Handled = true; return; }
        if (PenKey(e.Key)) { e.Handled = true; return; }
        if (PerspKey(e.Key)) { e.Handled = true; return; }
        if (WarpKey(e.Key)) { e.Handled = true; return; }
        if (PupKey(e.Key)) { e.Handled = true; return; }
        if (SelectKey(e.Key)) { e.Handled = true; return; }
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var fg = _tools.Color; var bg = _tools.BackgroundColor;
        if (ctrl && e.Key == Key.Z && !shift) _doc.Undo();
        else if (ctrl && (e.Key == Key.Y || (e.Key == Key.Z && shift))) _doc.Redo();
        else if (ctrl && (e.Key == Key.OemPlus || e.Key == Key.Add)) Canvas.ZoomBy(1.25);
        else if (ctrl && (e.Key == Key.OemMinus || e.Key == Key.Subtract)) Canvas.ZoomBy(1 / 1.25);
        else if (ctrl && e.Key == Key.D0) Canvas.FitToView();
        else if (!ctrl && shift && e.Key == Key.Q) ToggleQuickMask();
        else if (ctrl && shift && e.Key == Key.G) _doc.Ungroup();
        else if (ctrl && e.Key == Key.G) _layers.GroupSelected();
        else if (ctrl && e.Key == Key.T) StartFreeTransform();
        else if (ctrl && e.Key == Key.P) { if (TopLevel.GetTopLevel(this) is Window pw) _ = new PrintImageWindow(_doc).ShowDialog<bool>(pw); }
        else if (ctrl && e.Key == Key.X) _ = CopyAsync(false, true);
        else if (ctrl && shift && e.Key == Key.C) _ = CopyAsync(true, false);
        else if (ctrl && e.Key == Key.C) _ = CopyAsync(false, false);
        else if (ctrl && e.Key == Key.V) _ = PasteAsync();
        else if (e.Key == Key.Enter && _tools.Tool == ToolKind.Crop) _doc.CropToSelection();
        else if (e.Key == Key.Escape) _doc.Deselect();
        else if (ctrl && e.Key == Key.A) _doc.SelectAll();
        else if (ctrl && e.Key == Key.D) _doc.Deselect();
        else if (ctrl && shift && e.Key == Key.I) _doc.InvertSelection();
        else if (ctrl && e.Key == Key.I) Adjustments.Apply(_doc, Adjustment.Invert);
        else if (ctrl && e.Key == Key.Back) _doc.FillSelection(bg.r, bg.g, bg.b);
        else if (e.KeyModifiers == KeyModifiers.Alt && e.Key == Key.Back) _doc.FillSelection(fg.r, fg.g, fg.b);
        else if (e.Key == Key.Delete) _doc.ClearSelectionPixels();
        else if (ctrl && e.Key == Key.J) _doc.DuplicateLayer();
        else if (ctrl && e.Key == Key.E) _doc.MergeDown();
        else if (ctrl && shift && e.Key == Key.N) _doc.AddLayer();
        else if (!ctrl && e.KeyModifiers == KeyModifiers.None)
        {
            if (ImagePrefs.Current.KeyMap().TryGetValue(e.Key, out var toolId)) { RunToolShortcut(toolId); e.Handled = true; return; }
            switch (e.Key)
            {
                case Key.X: _color.Swap(); break;
                case Key.D: _color.Reset(); break;
                case Key.OemOpenBrackets: SizeOpt.Value = Math.Max(1, _tools.Size - (_tools.Size > 20 ? 5 : 1)); break;
                case Key.OemCloseBrackets: SizeOpt.Value = Math.Min(200, _tools.Size + (_tools.Size >= 20 ? 5 : 1)); break;
                default: return;
            }
        }
        else return;
        e.Handled = true;
    }

    // ── Aggiornamento pannelli ───────────────────────────────────────────────

    private void OnDocChanged()
    {
        OnDocChangedText();
        UndoBtn.IsEnabled = _doc.CanUndo;
        RedoBtn.IsEnabled = _doc.CanRedo;
        _layers.Refresh();
        RefreshHistory();
        UpdateStatus(-1, -1);
    }

    private void RefreshHistory()
    {
        var labels = _doc.History.ToList();
        var sig = labels.Count + "|" + (labels.Count > 0 ? labels[^1] : "");
        if (sig == _historySig) return;
        _historySig = sig;
        HistoryList.ItemsSource = labels.Count == 0 ? new List<string> { "—" } : Enumerable.Reverse(labels).Select(HistoryText).ToList();
    }

    private static string L(string key, string fallback)
    {
        var t = Loc.T(key);
        return t == key ? fallback : t;
    }

    private static readonly Dictionary<string, string> LegacyFilters = new()
    {
        ["Grayscale"] = "img.f.gray", ["Sepia"] = "img.f.sepia", ["Invert"] = "img.f.invert", ["Blur"] = "img.f.blur", ["Sharpen"] = "img.f.sharpen",
        ["Brightness"] = "img.f.bright.up", ["Contrast"] = "img.f.contrast.up", ["Saturation"] = "img.f.sat.up",
    };

    private static string FilterName(string id) =>
        AdjustOps.Find(id) is not null ? L("img.adj." + id, id) : LegacyFilters.TryGetValue(id, out var k) ? L(k, id) : id;

    private static string HistoryText(string label) =>
        label.StartsWith(HistoryLabels.Filter) ? L("img.hist.filter", "Filter: ") + FilterName(label[HistoryLabels.Filter.Length..]) : L("img.hist." + label, label);

    private void UpdateStatus(int x, int y)
    {
        var size = $"{_doc.Width} × {_doc.Height} px";
        StatusText.Text = x >= 0 && x < _doc.Width && y >= 0 && y < _doc.Height ? $"{x}, {y}    {size}" : size;
    }
}
