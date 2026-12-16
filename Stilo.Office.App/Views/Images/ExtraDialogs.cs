using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;
using Stilo.Office.Images.IO;

namespace Stilo.Office.App.Views.Images;

/// <summary>Finestre secondarie del modulo Immagini costruite in codice: riempimento, esportazione per il web, elaborazione in blocco, nome.</summary>
internal static class ExtraDialogs
{
    private static Window Make(string title, double width = 440) => new()
    {
        Title = title, Width = width, SizeToContent = SizeToContent.Height, CanResize = false,
        WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = new SolidColorBrush(Color.Parse("#FAF8F3")),
    };

    private static StackPanel Row(string label, Control c) => new()
    {
        Orientation = Orientation.Horizontal, Spacing = 10,
        Children = { new TextBlock { Text = label, Width = 150, VerticalAlignment = VerticalAlignment.Center }, c },
    };

    private static Button Btn(string text, Action click, bool primary = false)
    {
        var b = new Button { Content = text, MinWidth = 90, Padding = new Thickness(14, 6) };
        if (primary) b.Background = new SolidColorBrush(Color.Parse("#9C7434")) { }; if (primary) b.Foreground = Brushes.White;
        b.Click += (_, _) => click(); return b;
    }

    private static string Hex((byte r, byte g, byte b) c) => $"#{c.r:X2}{c.g:X2}{c.b:X2}";
    private static (byte r, byte g, byte b) FromHex(string h) { var c = Color.Parse(h); return (c.R, c.G, c.B); }

    // ── Nome (composizioni) ──────────────────────────────────────────────────────
    public static async Task<string?> AskTextAsync(Window owner, string title, string label, string initial)
    {
        var w = Make(title, 380); var box = new TextBox { Text = initial, Width = 220 }; string? result = null;
        w.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 14,
            Children =
            {
                Row(label, box),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Btn(Loc.T("btn.cancel"), () => w.Close()), Btn(Loc.T("btn.ok"), () => { result = box.Text; w.Close(); }, true) } },
            },
        };
        await w.ShowDialog(owner); return string.IsNullOrWhiteSpace(result) ? null : result.Trim();
    }

    // ── Modifica riempimento ──────────────────────────────────────────────────────
    public static async Task EditFillAsync(Window owner, ImageDoc doc, Layer layer)
    {
        if (ImageDoc.ReadFill(layer) is not { } f) return;
        var w = Make(Loc.T("img.fill.edit.title"));
        var kinds = new[] { ("solid", "img.fill.solid"), ("linear", "img.fill.linear"), ("radial", "img.fill.radial"), ("pattern", "img.fill.pattern") };
        var kind = new ComboBox { Width = 230 };
        foreach (var (_, key) in kinds) kind.Items.Add(Loc.T(key));
        kind.SelectedIndex = Math.Max(0, Array.FindIndex(kinds, k => k.Item1 == f.kind));
        var c1 = new ColorPickerButton { Hex = Hex(f.c1) }; var c2 = new ColorPickerButton { Hex = Hex(f.c2) };
        var angle = new NumericUpDown { Minimum = -360, Maximum = 360, Value = (decimal)f.angle, FormatString = "0", Width = 130 };
        var scale = new NumericUpDown { Minimum = 1, Maximum = 400, Value = (decimal)f.scale, FormatString = "0", Width = 130 };
        w.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 12,
            Children =
            {
                Row(Loc.T("img.fill.kind"), kind), Row(Loc.T("img.fill.color1"), c1), Row(Loc.T("img.fill.color2"), c2),
                Row(Loc.T("img.fill.angle"), angle), Row(Loc.T("img.fill.scale"), scale),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Btn(Loc.T("btn.cancel"), () => w.Close()),
                        Btn(Loc.T("btn.ok"), () => { doc.UpdateFillLayer(layer, kinds[Math.Max(0, kind.SelectedIndex)].Item1, FromHex(c1.Hex), FromHex(c2.Hex), (double)(angle.Value ?? 90), (double)(scale.Value ?? 8)); w.Close(); }, true) } },
            },
        };
        await w.ShowDialog(owner);
    }

    public static async Task EditShapeAsync(Window owner, ImageDoc doc, Layer layer)
    {
        if (ImageDoc.ReadShape(layer) is not { } sh) return;
        var w = Make(Loc.T("img.shape.title"));
        var hasFill = new CheckBox { Content = Loc.T("img.shape.fill"), IsChecked = sh.fill is not null };
        var c1 = new ColorPickerButton { Hex = Hex(sh.fill ?? (200, 60, 60)) };
        var hasStroke = new CheckBox { Content = Loc.T("img.shape.stroke"), IsChecked = sh.stroke is not null };
        var c2 = new ColorPickerButton { Hex = Hex(sh.stroke ?? (0, 0, 0)) };
        var width = new NumericUpDown { Minimum = 0, Maximum = 200, Value = (decimal)(sh.width > 0 ? sh.width : 3), FormatString = "0.#", Width = 130 };
        w.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 12,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { hasFill, c1 } },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { hasStroke, c2 } },
                Row(Loc.T("img.shape.width"), width),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Btn(Loc.T("btn.cancel"), () => w.Close()),
                        Btn(Loc.T("btn.ok"), () => { doc.UpdateShapeLayer(layer, null, hasFill.IsChecked == true ? FromHex(c1.Hex) : null, hasStroke.IsChecked == true ? FromHex(c2.Hex) : null, (double)(width.Value ?? 0)); w.Close(); }, true) } },
            },
        };
        await w.ShowDialog(owner);
    }

    public static async Task<bool> PreferencesAsync(Window owner)
    {
        var p = ImagePrefs.Current; var w = Make(Loc.T("img.pref.title"), 560); var ok = false;
        NumericUpDown N(double min, double max, double v) => new() { Minimum = (decimal)min, Maximum = (decimal)max, Value = (decimal)v, FormatString = "0.#", Width = 120 };
        var undo = N(ImagePrefs.MinUndo, ImagePrefs.MaxUndo, p.UndoSteps); var grid = N(2, 1000, p.GridSize); var qual = N(1, 100, p.ExportQuality);
        var unit = new ComboBox { Width = 160, ItemsSource = new[] { Loc.T("img.ruler.px"), Loc.T("img.ruler.cm"), Loc.T("img.ruler.in") }, SelectedIndex = p.RulerUnit };
        var rulers = new CheckBox { Content = Loc.T("img.pref.showrulers"), IsChecked = p.ShowRulers };
        var showGrid = new CheckBox { Content = Loc.T("img.pref.showgrid"), IsChecked = p.ShowGrid };
        var snap = new CheckBox { Content = Loc.T("img.view.snap"), IsChecked = p.SnapToGuides };
        var boxes = new Dictionary<string, TextBox>(); var err = new TextBlock { Foreground = Brushes.Firebrick, TextWrapping = TextWrapping.Wrap };
        var keyGrid = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (id, _) in ImagePrefs.ToolDefaults)
        {
            var tb = new TextBox { Text = p.KeyFor(id), Width = 38, MaxLength = 1, TextAlignment = TextAlignment.Center }; boxes[id] = tb;
            keyGrid.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 3, 14, 3), Width = 170, Children = { new TextBlock { Text = Loc.T("img.pref.tool." + id), Width = 100, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }, tb } });
        }
        void Save()
        {
            var used = new HashSet<string>();
            foreach (var (id, def) in ImagePrefs.ToolDefaults)
            {
                var t = (boxes[id].Text ?? "").Trim().ToUpperInvariant();
                if (t.Length == 0 && def.Length == 0) continue;   // strumento senza scorciatoia
                if (t.Length != 1 || !char.IsLetterOrDigit(t[0]) || !Enum.TryParse<Key>(t, out _) || ImagePrefs.Reserved.Contains(t) || !used.Add(t)) { err.Text = string.Format(Loc.T("img.pref.badkey"), Loc.T("img.pref.tool." + id)); return; }
            }
            p.UndoSteps = (int)(undo.Value ?? 40); p.GridSize = (double)(grid.Value ?? 32); p.ExportQuality = (int)(qual.Value ?? 85); p.RulerUnit = Math.Max(0, unit.SelectedIndex);
            p.ShowRulers = rulers.IsChecked == true; p.ShowGrid = showGrid.IsChecked == true; p.SnapToGuides = snap.IsChecked == true;
            p.Shortcuts.Clear(); foreach (var (id, def) in ImagePrefs.ToolDefaults) { var t = boxes[id].Text!.Trim().ToUpperInvariant(); if (t != def) p.Shortcuts[id] = t; }
            p.Save(); ok = true; w.Close();
        }
        void Reset() { foreach (var (id, def) in ImagePrefs.ToolDefaults) boxes[id].Text = def; undo.Value = 40; grid.Value = 32; qual.Value = 85; unit.SelectedIndex = 0; rulers.IsChecked = false; showGrid.IsChecked = false; snap.IsChecked = true; err.Text = ""; }
        w.Content = new ScrollViewer { MaxHeight = 640, Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 10,
            Children =
            {
                Row(Loc.T("img.pref.undo"), undo), Row(Loc.T("img.pref.unit"), unit), Row(Loc.T("img.pref.grid"), grid), Row(Loc.T("img.pref.quality"), qual),
                rulers, showGrid, snap,
                new TextBlock { Text = Loc.T("img.pref.shortcuts"), FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) },
                new TextBlock { Text = Loc.T("img.pref.shortcuts.hint"), TextWrapping = TextWrapping.Wrap, Opacity = 0.7 },
                keyGrid, err,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Btn(Loc.T("img.pref.reset"), Reset), Btn(Loc.T("btn.cancel"), () => w.Close()), Btn(Loc.T("btn.ok"), Save, true) } },
            },
        } };
        await w.ShowDialog(owner); return ok;
    }

    public static async Task MatchColorAsync(Window owner, ImageDoc doc)
    {
        var w = Make(Loc.T("img.match.title"), 480); var target = doc.Active;
        var others = doc.Layers.Where(l => !ReferenceEquals(l, target) && !l.IsGroup).ToList();
        var src = new ComboBox { Width = 230, ItemsSource = others.Select(l => l.Name).ToList(), SelectedIndex = others.Count > 0 ? 0 : -1 };
        var strength = new Slider { Minimum = 0, Maximum = 100, Value = 100, Width = 200 };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Firebrick };
        var fileBtn = Btn(Loc.T("img.match.fromfile"), async () =>
        {
            var r = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { FileTypeFilter = [new FilePickerFileType("Images") { Patterns = [.. FileFormats.ImageExtensions.Select(e => "*" + e)] }] });
            if (r.Count > 0 && r[0].TryGetLocalPath() is { } p) { try { var other = ImageIO.Load(p); doc.MatchColorTo(target, other.FlattenForExport(), strength.Value / 100); w.Close(); } catch (Exception ex) { status.Text = ex.Message; } }
        });
        w.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 12,
            Children =
            {
                Row(Loc.T("img.match.source"), src), Row(Loc.T("img.match.strength"), strength), fileBtn, status,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Btn(Loc.T("btn.cancel"), () => w.Close()),
                        Btn(Loc.T("btn.ok"), () => { if (src.SelectedIndex >= 0) doc.MatchColor(target, others[src.SelectedIndex], strength.Value / 100); w.Close(); }, true) } },
            },
        };
        await w.ShowDialog(owner);
    }

    public static async Task StraightenAsync(Window owner, ImageDoc doc)
    {
        var w = Make(Loc.T("img.straighten.title"), 400);
        var angle = new NumericUpDown { Minimum = -45, Maximum = 45, Value = 0, Increment = (decimal)0.5, FormatString = "0.0", Width = 130 };
        var crop = new CheckBox { Content = Loc.T("img.straighten.crop"), IsChecked = true };
        w.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 12,
            Children =
            {
                Row(Loc.T("img.straighten.angle"), angle), crop,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Btn(Loc.T("btn.cancel"), () => w.Close()), Btn(Loc.T("btn.ok"), () => { doc.Straighten((double)(angle.Value ?? 0), crop.IsChecked == true); w.Close(); }, true) } },
            },
        };
        await w.ShowDialog(owner);
    }

    public static async Task ContentScaleAsync(Window owner, ImageDoc doc)
    {
        var w = Make(Loc.T("img.cas.title"), 420);
        var nw = new NumericUpDown { Minimum = 1, Maximum = doc.Width * 2, Value = doc.Width, FormatString = "0", Width = 130 };
        var nh = new NumericUpDown { Minimum = 1, Maximum = doc.Height * 2, Value = doc.Height, FormatString = "0", Width = 130 };
        var prot = new CheckBox { Content = Loc.T("img.cas.protect"), IsChecked = true, IsEnabled = doc.HasSelection };
        var status = new TextBlock { Opacity = 0.7, TextWrapping = TextWrapping.Wrap };
        w.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 12,
            Children =
            {
                Row(Loc.T("img.cas.width"), nw), Row(Loc.T("img.cas.height"), nh), prot,
                new TextBlock { Text = Loc.T("img.cas.hint"), TextWrapping = TextWrapping.Wrap, Opacity = 0.7 }, status,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Btn(Loc.T("btn.cancel"), () => w.Close()), Btn(Loc.T("btn.ok"), () => { if (doc.ContentAwareScale((int)(nw.Value ?? doc.Width), (int)(nh.Value ?? doc.Height), prot.IsChecked == true)) w.Close(); else status.Text = Loc.T("img.cas.nochange"); }, true) } },
            },
        };
        await w.ShowDialog(owner);
    }

    public static async Task DecontaminateAsync(Window owner, ImageDoc doc)
    {
        var w = Make(Loc.T("img.decon.title"), 400);
        var radius = new NumericUpDown { Minimum = 1, Maximum = 20, Value = 3, FormatString = "0", Width = 130 };
        w.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 12,
            Children =
            {
                Row(Loc.T("img.decon.radius"), radius), new TextBlock { Text = Loc.T("img.decon.hint"), TextWrapping = TextWrapping.Wrap, Opacity = 0.7 },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Btn(Loc.T("btn.cancel"), () => w.Close()), Btn(Loc.T("btn.ok"), () => { doc.DecontaminateEdges(doc.Active, (int)(radius.Value ?? 3)); w.Close(); }, true) } },
            },
        };
        await w.ShowDialog(owner);
    }

    public static async Task GradientAsync(Window owner, ImageDoc doc, Layer? existing, (byte r, byte g, byte b) c1, (byte r, byte g, byte b) c2)
    {
        var g = GradientSpec.Parse(existing?.GradientSpec) ?? new GradientSpec { Stops = [new(0, c1.r, c1.g, c1.b, 255), new(1, c2.r, c2.g, c2.b, 255)] };
        if (await PickGradientAsync(owner, g) is not { } spec) return;
        if (existing is not null) doc.UpdateGradientLayer(existing, spec); else doc.AddGradientLayer(spec);
    }

    /// <summary>Finestra di modifica della sfumatura: restituisce la nuova sfumatura o null se annullata.</summary>
    public static async Task<GradientSpec?> PickGradientAsync(Window owner, GradientSpec g)
    {
        var w = Make(Loc.T("img.grad.title"), 520); GradientSpec? result = null;
        var style = new ComboBox { Width = 200, ItemsSource = new[] { "grad.linear", "grad.radial", "grad.angular", "grad.reflected", "grad.diamond" }.Select(k => Loc.T("img." + k)).ToList(), SelectedIndex = (int)g.Style };
        var angle = new NumericUpDown { Minimum = -360, Maximum = 360, Value = (decimal)g.Angle, FormatString = "0", Width = 120 };
        const int Max = 6; var rows = new List<(CheckBox on, NumericUpDown pos, ColorPickerButton col, NumericUpDown alpha)>(); var list = new StackPanel { Spacing = 6 };
        for (var i = 0; i < Max; i++)
        {
            var s = i < g.Stops.Count ? g.Stops[i] : new GradStop((double)i / (Max - 1), 128, 128, 128, 255);
            var on = new CheckBox { IsChecked = i < g.Stops.Count, Content = (i + 1).ToString(), Width = 54 };
            var pos = new NumericUpDown { Minimum = 0, Maximum = 100, Value = (decimal)(s.Pos * 100), FormatString = "0", Width = 100 };
            var col = new ColorPickerButton { Hex = Hex((s.R, s.G, s.B)) };
            var al = new NumericUpDown { Minimum = 0, Maximum = 100, Value = (decimal)Math.Round(s.A / 2.55), FormatString = "0", Width = 100 };
            rows.Add((on, pos, col, al));
            list.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { on, pos, col, al } });
        }
        var head = new TextBlock { Text = Loc.T("img.grad.header"), Opacity = 0.7 };
        GradientSpec Build()
        {
            var spec = new GradientSpec { Style = (GradientStyle)Math.Max(0, style.SelectedIndex), Angle = (double)(angle.Value ?? 90), Stops = [] };
            foreach (var r in rows) if (r.on.IsChecked == true) { var c = FromHex(r.col.Hex); spec.Stops.Add(new GradStop((double)(r.pos.Value ?? 0) / 100, c.r, c.g, c.b, (byte)Math.Clamp((double)(r.alpha.Value ?? 100) * 2.55 + 0.5, 0, 255))); }
            return spec.Normalized();
        }
        w.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 10,
            Children =
            {
                Row(Loc.T("img.fill.kind"), style), Row(Loc.T("img.fill.angle"), angle), head, list,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Btn(Loc.T("btn.cancel"), () => w.Close()),
                        Btn(Loc.T("btn.ok"), () => { result = Build(); w.Close(); }, true) } },
            },
        };
        await w.ShowDialog(owner); return result;
    }

    // ── Esportazione per il web ───────────────────────────────────────────────────
    private static ComboBox FormatBox() { var c = new ComboBox { Width = 160 }; foreach (var s in new[] { "PNG", "JPEG", "GIF" }) c.Items.Add(s); c.SelectedIndex = 1; return c; }

    public static async Task WebExportAsync(Window owner, ImageDoc doc)
    {
        var w = Make(Loc.T("img.webexp.title"), 480);
        var fmt = FormatBox();
        var quality = new Slider { Minimum = 1, Maximum = 100, Value = ImagePrefs.Current.ExportQuality, Width = 200 };
        var qtext = new TextBlock { Text = ImagePrefs.Current.ExportQuality.ToString(), Width = 30, VerticalAlignment = VerticalAlignment.Center };
        var maxw = new NumericUpDown { Minimum = 0, Maximum = 16000, Value = 0, FormatString = "0", Width = 130 };
        var info = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#6B6558")) };
        byte[]? last = null; var stamp = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        void Estimate()
        {
            var my = ++stamp; var f = (WebFormat)Math.Max(0, fmt.SelectedIndex); var q = (int)quality.Value; var mw = (int)(maxw.Value ?? 0);
            quality.IsEnabled = f == WebFormat.Jpeg;
            _ = Task.Run(() =>
            {
                try { var b = WebExport.Encode(doc, f, q, mw); return (b, (string?)null); } catch (Exception ex) { return (null, ex.Message); }
            }).ContinueWith(t => Dispatcher.UIThread.Post(() =>
            {
                if (my != stamp) return;
                var (b, err) = t.Result; last = b;
                var ow = mw > 0 && doc.Width > mw ? mw : doc.Width; var oh = mw > 0 && doc.Width > mw ? Math.Max(1, (int)Math.Round(doc.Height * (double)mw / doc.Width)) : doc.Height;
                info.Text = err ?? string.Format(Loc.T("img.webexp.estimate"), b!.Length >= 1048576 ? (b.Length / 1048576.0).ToString("0.0") + " MB" : (b.Length / 1024.0).ToString("0.0") + " KB", ow, oh);
            }));
        }
        timer.Tick += (_, _) => { timer.Stop(); Estimate(); };
        void Soon() { timer.Stop(); timer.Start(); }
        fmt.SelectionChanged += (_, _) => Soon();
        quality.PropertyChanged += (_, e) => { if (e.Property == Slider.ValueProperty) { qtext.Text = ((int)quality.Value).ToString(); Soon(); } };
        maxw.ValueChanged += (_, _) => Soon();
        var save = Btn(Loc.T("img.webexp.save"), async () =>
        {
            if (last is null) return;
            var f = (WebFormat)Math.Max(0, fmt.SelectedIndex); var ext = WebExport.Extension(f);
            var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { DefaultExtension = ext.TrimStart('.'), SuggestedFileName = "image" + ext, FileTypeChoices = [new FilePickerFileType(f.ToString()) { Patterns = ["*" + ext] }] });
            if (file?.TryGetLocalPath() is { } p) { await File.WriteAllBytesAsync(p, last); info.Text = string.Format(Loc.T("img.webexp.saved"), p); }
        }, true);
        w.Closed += (_, _) => { timer.Stop(); stamp++; };
        w.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 12,
            Children =
            {
                Row(Loc.T("img.webexp.format"), fmt),
                Row(Loc.T("img.webexp.quality"), new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { quality, qtext } }),
                Row(Loc.T("img.webexp.maxw"), maxw), info,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { Btn(Loc.T("btn.cancel"), () => w.Close()), save } },
            },
        };
        Estimate();
        await w.ShowDialog(owner);
    }

    // ── Elaborazione in blocco ────────────────────────────────────────────────────
    public static async Task BatchAsync(Window owner)
    {
        var w = Make(Loc.T("img.batch.title"), 500);
        var fmt = FormatBox();
        var quality = new NumericUpDown { Minimum = 1, Maximum = 100, Value = ImagePrefs.Current.ExportQuality, FormatString = "0", Width = 130 };
        var maxw = new NumericUpDown { Minimum = 0, Maximum = 16000, Value = 0, FormatString = "0", Width = 130 };
        var files = new List<string>(); string? outDir = null;
        var filesText = new TextBlock { VerticalAlignment = VerticalAlignment.Center }; var outText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 220 };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var run = Btn(Loc.T("img.batch.run"), () => { }, true);
        var pick = Btn(Loc.T("img.batch.pickfiles"), async () =>
        {
            var r = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = true, FileTypeFilter = [new FilePickerFileType("Images") { Patterns = [.. FileFormats.ImageExtensions.Select(e => "*" + e)] }] });
            files = r.Select(f => f.TryGetLocalPath()).Where(p => p is not null).Select(p => p!).ToList();
            filesText.Text = string.Format(Loc.T("img.batch.nfiles"), files.Count);
        });
        var pickOut = Btn(Loc.T("img.batch.outdir"), async () =>
        {
            var r = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions());
            outDir = r.Count > 0 ? r[0].TryGetLocalPath() : outDir; outText.Text = outDir;
        });
        run.Click += async (_, _) =>
        {
            if (files.Count == 0 || outDir is null) { status.Text = Loc.T("img.batch.needboth"); return; }
            run.IsEnabled = false; var f = (WebFormat)Math.Max(0, fmt.SelectedIndex); var q = (int)(quality.Value ?? 85); var mw = (int)(maxw.Value ?? 0); var od = outDir; var fl = files.ToList();
            var res = await Task.Run(() => WebExport.Batch(fl, od, f, q, mw, (d, t) => Dispatcher.UIThread.Post(() => status.Text = string.Format(Loc.T("img.batch.progress"), d, t))));
            status.Text = string.Format(Loc.T("img.batch.result"), res.Done, res.Failed.Count) + (res.Failed.Count > 0 ? "\n" + string.Join("\n", res.Failed.Take(5).Select(x => Path.GetFileName(x.file) + ": " + x.error)) : "");
            run.IsEnabled = true;
        };
        w.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 12,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { pick, filesText } },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { pickOut, outText } },
                Row(Loc.T("img.webexp.format"), fmt), Row(Loc.T("img.webexp.quality"), quality), Row(Loc.T("img.webexp.maxw"), maxw), status,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { Btn(Loc.T("btn.cancel"), () => w.Close()), run } },
            },
        };
        await w.ShowDialog(owner);
    }
}

/// <summary>Navigatore: miniatura dell'immagine con il riquadro della zona visibile; clic o trascinamento spostano la vista.</summary>
public sealed class NavigatorPanel : Border
{
    private readonly ImageDoc _doc; private readonly ImageCanvas _canvas; private readonly NavView _view = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool _dirty = true;

    public NavigatorPanel(ImageDoc doc, ImageCanvas canvas)
    {
        _doc = doc; _canvas = canvas; Child = _view; Height = 200;
        _view.Moved += (ix, iy) => _canvas.CenterOn(ix, iy);
        doc.Changed += () => _dirty = true;
        _timer.Tick += (_, _) => { if (IsEffectivelyVisible) Refresh(); };
        AttachedToVisualTree += (_, _) => { _timer.Start(); _dirty = true; Refresh(); };
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    private void Refresh()
    {
        if (_dirty)
        {
            _dirty = false;
            var buf = new byte[_doc.Width * _doc.Height * 4]; _doc.ComposeBgraPremultiplied(buf);
            var bmp = new Avalonia.Media.Imaging.WriteableBitmap(new PixelSize(_doc.Width, _doc.Height), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
            using (var fb = bmp.Lock()) System.Runtime.InteropServices.Marshal.Copy(buf, 0, fb.Address, buf.Length);
            _view.Bitmap = bmp; _view.ImgW = _doc.Width; _view.ImgH = _doc.Height;
        }
        _view.Visible = _canvas.VisibleImageRect(); _view.InvalidateVisual();
    }

    private sealed class NavView : Control
    {
        public Avalonia.Media.Imaging.WriteableBitmap? Bitmap; public int ImgW, ImgH; public Rect Visible;
        public event Action<double, double>? Moved; private bool _drag;
        private (double s, double ox, double oy) Fit() { var s = Math.Min(Bounds.Width / Math.Max(1, ImgW), Bounds.Height / Math.Max(1, ImgH)); return (s, (Bounds.Width - ImgW * s) / 2, (Bounds.Height - ImgH * s) / 2); }
        public override void Render(DrawingContext ctx)
        {
            if (Bitmap is null || ImgW == 0) return;
            var (s, ox, oy) = Fit();
            ctx.DrawImage(Bitmap, new Rect(0, 0, ImgW, ImgH), new Rect(ox, oy, ImgW * s, ImgH * s));
            var r = new Rect(ox + Visible.X * s, oy + Visible.Y * s, Visible.Width * s, Visible.Height * s);
            ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(30, 220, 40, 40)), new Pen(new SolidColorBrush(Color.Parse("#D93025")), 1.5), r);
        }
        private void Go(PointerEventArgs e) { var (s, ox, oy) = Fit(); var p = e.GetPosition(this); Moved?.Invoke((p.X - ox) / s, (p.Y - oy) / s); }
        protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); _drag = true; e.Pointer.Capture(this); Go(e); }
        protected override void OnPointerMoved(PointerEventArgs e) { base.OnPointerMoved(e); if (_drag) Go(e); }
        protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); _drag = false; e.Pointer.Capture(null); }
    }
}


