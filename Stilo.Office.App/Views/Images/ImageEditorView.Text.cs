using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

// Strumento Testo: si scrive direttamente sul canvas e si riapre il testo cliccandoci sopra; le proprietà stanno nella barra delle opzioni.
public sealed partial class ImageEditorView
{
    private TextSpec _txt = new();
    private bool _textTool, _loadingOpts, _editing, _outlineToggled;
    private Layer? _editLayer;
    private readonly DispatcherTimer _rerender = new() { Interval = TimeSpan.FromMilliseconds(250) };

    private void InitTextOptions()
    {
        var fonts = FontManager.Current.SystemFonts.Select(f => f.Name).Distinct().OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
        FontOpt.ItemsSource = fonts;
        FontOpt.SelectedItem = fonts.FirstOrDefault(n => n == "Segoe UI") ?? fonts.FirstOrDefault();

        FontOpt.SelectionChanged += (_, _) => OnTextOptChanged();
        InitPathTextOptions();
        FontSizeOpt.ValueChanged += (_, _) => OnTextOptChanged();
        var aligns = new[] { AlignL, AlignC, AlignR, AlignJ };
        foreach (var a in aligns)
            a.IsCheckedChanged += (_, _) =>
            {
                if (_loadingOpts) return;
                if (a.IsChecked != true) { if (aligns.All(o => o.IsChecked != true)) a.IsChecked = true; return; }   // sempre una scelta attiva
                foreach (var o in aligns.Where(o => o != a)) o.IsChecked = false;
                OnTextOptChanged();
            };
        AlignL.IsChecked = true;
        foreach (var t in new[] { BoldOpt, ItalicOpt, UnderlineOpt, StrikeOpt, CapsOpt })
            t.IsCheckedChanged += (_, _) => OnTextOptChanged();
        OutlineOpt.IsCheckedChanged += (_, _) => { _outlineToggled = true; OnTextOptChanged(); };
        foreach (var s in new[] { LineHeightOpt, SpacingOpt, IndentOpt, OutlineWidthOpt, WrapWidthOpt }) s.ValueChanged += _ => OnTextOptChanged();

        InlineBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape || (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control))) { CommitText(); e.Handled = true; }
        };
        Canvas.ViewChanged += () => { if (_editing) { ApplyInlineStyle(); PositionInline(); } };
        _rerender.Tick += (_, _) => { _rerender.Stop(); RerenderActiveText(); };
    }

    private void ShowOptionGroup(string tag, bool visible)
    {
        foreach (var c in OptionsPanel.Children.OfType<Control>().Where(c => c.Tag as string == tag)) c.IsVisible = visible;
        RefreshOptionsBar();
    }

    private static bool IsText(Layer l) => !l.IsGroup && l.TextData is not null;

    private void ActivateText()
    {
        SelectTool(ToolKind.Picker);    // segnaposto: i clic vanno al gancio del testo, non al contagocce
        _textTool = true;
        Canvas.Intercept = OnTextClick;
        Canvas.Cursor = new Cursor(StandardCursorType.Ibeam);
        TextBtn.Classes.Set("active", true);
        foreach (var b in ToolButtons().Where(b => b != TextBtn)) b.Classes.Set("active", false);
        OpacityOpt.IsVisible = false;
        ShowOptionGroup("txt", true);
        RefreshPathOpt(_txt.PathName);
        if (TextSpec.FromJson(_doc.Active.TextData) is { } s) LoadOptions(s);
    }

    // ── Opzioni ↔ parametri ──────────────────────────────────────────────────
    private TextSpec ReadOptions()
    {
        var spec = _txt with
        {
            Font = FontOpt.SelectedItem as string ?? "Segoe UI",
            Size = (double)(FontSizeOpt.Value ?? 48),
            Bold = BoldOpt.IsChecked == true, Italic = ItalicOpt.IsChecked == true, Underline = UnderlineOpt.IsChecked == true,
            Strike = StrikeOpt.IsChecked == true, AllCaps = CapsOpt.IsChecked == true,
            Align = AlignL.IsChecked == true ? 0 : AlignC.IsChecked == true ? 1 : AlignR.IsChecked == true ? 2 : AlignJ.IsChecked == true ? 3 : 0,
            LineHeight = LineHeightOpt.Value, Spacing = SpacingOpt.Value, Indent = IndentOpt.Value,
            Width = WrapWidthOpt.Value < 20 ? 0 : WrapWidthOpt.Value,
            Outline = OutlineOpt.IsChecked == true, OutlineWidth = OutlineWidthOpt.Value,
            PathName = _pathOpt?.SelectedIndex > 0 ? _pathOpt.SelectedItem as string : null, PathOffset = (double)(_pathOffsetOpt?.Value ?? 0),
        };
        if (_outlineToggled && spec.Outline) { var bg = _tools.BackgroundColor; spec = spec with { OR = bg.r, OG = bg.g, OB = bg.b }; }
        _outlineToggled = false;
        return spec;
    }

    private void LoadOptions(TextSpec s)
    {
        _loadingOpts = true;
        _txt = s;
        FontOpt.SelectedItem = s.Font; FontSizeOpt.Value = (decimal)s.Size;
        BoldOpt.IsChecked = s.Bold; ItalicOpt.IsChecked = s.Italic; UnderlineOpt.IsChecked = s.Underline; StrikeOpt.IsChecked = s.Strike; CapsOpt.IsChecked = s.AllCaps;
        AlignL.IsChecked = s.Align == 0; AlignC.IsChecked = s.Align == 1; AlignR.IsChecked = s.Align == 2; AlignJ.IsChecked = s.Align == 3;
        LineHeightOpt.Value = s.LineHeight; SpacingOpt.Value = s.Spacing; IndentOpt.Value = s.Indent; WrapWidthOpt.Value = s.Width;
        OutlineOpt.IsChecked = s.Outline; OutlineWidthOpt.Value = s.OutlineWidth;
        RefreshPathOpt(s.PathName); if (_pathOffsetOpt is not null) _pathOffsetOpt.Value = (decimal)s.PathOffset;
        _loadingOpts = false;
    }

    private void OnTextOptChanged()
    {
        if (_loadingOpts || !_textTool) return;
        _txt = ReadOptions();
        if (_editing) { ApplyInlineStyle(); PositionInline(); }
        else if (IsText(_doc.Active)) { _rerender.Stop(); _rerender.Start(); }
    }

    /// <summary>Riapplica le proprietà al livello di testo attivo (una sola voce di cronologia per ritocco).</summary>
    private void RerenderActiveText()
    {
        var layer = _doc.Active;
        if (TextSpec.FromJson(layer.TextData) is not { } old) return;
        var spec = _txt with { Text = old.Text, X = old.X, Y = old.Y, R = old.R, G = old.G, B = old.B };
        WriteText(layer, spec);
    }

    private void WriteText(Layer? layer, TextSpec spec)
    {
        var onPath = spec.PathName is not null ? _doc.Paths.FirstOrDefault(p => p.Name == spec.PathName) : null;
        var r = onPath is { IsEmpty: false } ? TextRaster.RenderOnPath(spec, onPath) : TextRaster.Render(spec);
        if (r is null) return;
        spec = onPath is { IsEmpty: false } ? spec with { X = r.BX, Y = r.BY, W = r.TextW, H = r.TextH } : spec with { W = r.TextW, H = r.TextH };
        var clip = new ClipPixels(r.Width, r.Height, r.Rgba, r.X, r.Y);
        var first = spec.Text.Split('\n')[0].Trim();
        var name = first.Length > 24 ? first[..24] + "…" : first;
        if (layer is null) _doc.AddTextLayer(clip, name, spec.ToJson());
        else _doc.SetTextContent(layer, clip, spec.ToJson(), name);
    }

    private void OnDocChangedText()
    {
        if (!_textTool || _editing) return;
        if (TextSpec.FromJson(_doc.Active.TextData) is { } s && !_rerender.IsEnabled) LoadOptions(s);
    }

    private void OnTextFx(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => StyleAsync();

    // ── Modifica sul canvas ──────────────────────────────────────────────────
    private void OnTextClick(double x, double y)
    {
        CommitText();
        for (var i = _doc.Layers.Count - 1; i >= 0; i--)
        {
            var l = _doc.Layers[i];
            if (!IsText(l) || !_doc.IsShown(l) || TextSpec.FromJson(l.TextData) is not { } s) continue;
            if (x >= s.X - 2 && y >= s.Y - 2 && x <= s.X + s.W + 2 && y <= s.Y + s.H + 2)
            {
                _doc.ActiveIndex = i;
                BeginEdit(l, s);
                return;
            }
        }
        var fg = _tools.Color;
        BeginEdit(null, ReadOptions() with { Text = "", X = (int)Math.Round(x), Y = (int)Math.Round(y), R = fg.r, G = fg.g, B = fg.b });
    }

    private void BeginEdit(Layer? layer, TextSpec spec)
    {
        _editLayer = layer;
        if (layer is not null) { LoadOptions(spec); _doc.SetEditHidden(layer, true); } else _txt = spec;
        _editing = true;
        InlineBox.Text = spec.Text;
        InlineFrame.IsVisible = true;
        ApplyInlineStyle();
        PositionInline();
        InlineBox.Focus();
        InlineBox.CaretIndex = InlineBox.Text?.Length ?? 0;
    }

    private void ApplyInlineStyle()
    {
        var z = Canvas.Zoom;
        InlineBox.FontFamily = new FontFamily(_txt.Font);
        InlineBox.FontSize = Math.Max(4, _txt.Size * z);
        InlineBox.FontWeight = _txt.Bold ? FontWeight.Bold : FontWeight.Normal;
        InlineBox.FontStyle = _txt.Italic ? FontStyle.Italic : FontStyle.Normal;
        InlineBox.Foreground = new SolidColorBrush(Color.FromRgb(_txt.R, _txt.G, _txt.B));
        InlineBox.TextAlignment = _txt.Align switch { 1 => TextAlignment.Center, 2 => TextAlignment.Right, 3 => TextAlignment.Justify, _ => TextAlignment.Left };
        InlineBox.LineHeight = Math.Abs(_txt.LineHeight - 100) < 0.5 ? double.NaN : _txt.Size * z * 1.25 * _txt.LineHeight / 100.0;
        InlineBox.LetterSpacing = _txt.Spacing * z;
        InlineBox.TextWrapping = _txt.Width > 0 ? TextWrapping.Wrap : TextWrapping.NoWrap;
        InlineBox.Width = _txt.Width > 0 ? _txt.Width * z : double.NaN;
    }

    private void PositionInline()
    {
        Avalonia.Controls.Canvas.SetLeft(InlineFrame, Canvas.Origin.X + _txt.X * Canvas.Zoom - 3);
        Avalonia.Controls.Canvas.SetTop(InlineFrame, Canvas.Origin.Y + _txt.Y * Canvas.Zoom - 3);
    }

    /// <summary>Conferma il testo in modifica: crea il livello (o aggiorna quello esistente) in una sola voce di cronologia.</summary>
    private void CommitText()
    {
        if (!_editing) return;
        _editing = false;
        InlineFrame.IsVisible = false;
        var layer = _editLayer; _editLayer = null;
        var text = InlineBox.Text ?? "";
        if (string.IsNullOrWhiteSpace(text))
        {
            if (layer is not null) _doc.SetEditHidden(layer, false);
            return;
        }
        var spec = _txt with { Text = text };
        if (layer is not null && TextSpec.FromJson(layer.TextData) is { } old && old == spec) { _doc.SetEditHidden(layer, false); return; }
        WriteText(layer, spec);
        if (layer is not null) _doc.SetEditHidden(layer, false);
        Focus();
    }
}

public sealed partial class ImageEditorView
{
    private ComboBox? _pathOpt; private NumericUpDown? _pathOffsetOpt;

    /// <summary>Campi «testo su tracciato»: scelta del tracciato e distanza iniziale lungo di esso.</summary>
    private void InitPathTextOptions()
    {
        _pathOpt = new ComboBox { MinWidth = 140, MinHeight = 30, FontSize = 12.5 };
        ToolTip.SetTip(_pathOpt, Loc.T("img.text.onpath"));
        _pathOffsetOpt = new NumericUpDown { Minimum = 0, Maximum = 100000, Value = 0, FormatString = "0", Width = 110, MinHeight = 30 };
        ToolTip.SetTip(_pathOffsetOpt, Loc.T("img.text.pathoffset"));
        _pathOpt.SelectionChanged += (_, _) => OnTextOptChanged();
        _pathOffsetOpt.ValueChanged += (_, _) => OnTextOptChanged();
        if (FontSizeOpt.Parent is Panel p) { var i = p.Children.IndexOf(FontSizeOpt) + 1; p.Children.Insert(i, _pathOffsetOpt); p.Children.Insert(i, _pathOpt); }
        RefreshPathOpt(null);
    }

    private void RefreshPathOpt(string? select)
    {
        if (_pathOpt is null) return; var was = _loadingOpts; _loadingOpts = true;
        var names = new List<string> { Loc.T("img.text.nopath") }; names.AddRange(_doc.Paths.Select(p => p.Name));
        _pathOpt.ItemsSource = names; _pathOpt.SelectedIndex = select is not null && names.IndexOf(select) is var k and > 0 ? k : 0; _loadingOpts = was;
    }
}
