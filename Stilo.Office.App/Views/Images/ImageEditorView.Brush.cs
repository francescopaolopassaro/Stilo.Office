using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

public sealed partial class ImageEditorView
{
    private Button _tipBtn = null!;
    private Button? _presetBtn, _removeBgBtn;
    private readonly List<(OptionSlider slider, Func<double> get)> _tipSliders = [];

    /// <summary>Pulsante «Punta» nella barra opzioni: forma, angolo, rotondità, spaziatura, dispersione e variazioni del pennello.</summary>
    private void InitBrushTip()
    {
        var tip = _tools.Tip;
        var shape = new ComboBox { MinHeight = 30, HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var (s, k) in new[] { (TipShape.Round, "img.tip.round"), (TipShape.Square, "img.tip.square"), (TipShape.Diamond, "img.tip.diamond"), (TipShape.Cross, "img.tip.cross"), (TipShape.Star, "img.tip.star") })
            shape.Items.Add(new ComboBoxItem { Content = Loc.T(k), Tag = s });
        shape.SelectedIndex = 0;
        shape.SelectionChanged += (_, _) => { if (shape.SelectedItem is ComboBoxItem { Tag: TipShape s }) tip.Shape = s; };
        var follow = new CheckBox { Content = Loc.T("img.tip.follow") };
        follow.IsCheckedChanged += (_, _) => tip.AngleFollowsStroke = follow.IsChecked == true;
        var panel = new StackPanel { Spacing = 8, Width = 300 };
        panel.Children.Add(new TextBlock { Text = Loc.T("img.tip.shape"), FontWeight = Avalonia.Media.FontWeight.SemiBold });
        panel.Children.Add(shape);
        OptionSlider Add(string key, double min, double max, double val, string suffix, Action<double> set)
        {
            var o = new OptionSlider { Label = Loc.T(key), Minimum = min, Maximum = max, Value = val, Suffix = suffix };
            o.ValueChanged += set; panel.Children.Add(o); return o;
        }
        _tipSliders.Add((Add("img.tip.angle", 0, 360, 0, "°", v => tip.Angle = v), () => tip.Angle));
        _tipSliders.Add((Add("img.tip.roundness", 10, 100, 100, "%", v => tip.Roundness = v / 100), () => tip.Roundness * 100));
        _tipSliders.Add((Add("img.tip.spacing", 5, 300, 15, "%", v => tip.Spacing = v / 100), () => tip.Spacing * 100));
        _tipSliders.Add((Add("img.tip.scatter", 0, 300, 0, "%", v => tip.Scatter = v / 100), () => tip.Scatter * 100));
        _tipSliders.Add((Add("img.tip.sizejitter", 0, 100, 0, "%", v => tip.SizeJitter = v / 100), () => tip.SizeJitter * 100));
        _tipSliders.Add((Add("img.tip.opjitter", 0, 100, 0, "%", v => tip.OpacityJitter = v / 100), () => tip.OpacityJitter * 100));
        _tipSliders.Add((Add("img.tip.grain", 0, 100, 0, "%", v => tip.Grain = v / 100), () => tip.Grain * 100));
        _tipSliders.Add((Add("img.tip.flow", 5, 100, 100, "%", v => tip.Flow = v / 100), () => tip.Flow * 100));
        panel.Children.Add(follow);
        _tipBtn = new Button { Content = Loc.T("img.tip.btn"), Flyout = new Flyout { Content = panel, Placement = PlacementMode.BottomEdgeAlignedLeft }, IsVisible = false };
        _tipBtn.Classes.Add("dlg");
        OptionsPanel.Children.Add(_tipBtn);
        InitBrushPresets();
    }
    /// <summary>Menu «Pennelli» (stile Paint): ogni voce mostra un'anteprima del tratto; la scelta imposta punta, durezza, grana e flusso.</summary>
    private void InitBrushPresets()
    {
        var list = new ListBox { Width = 260, MaxHeight = 460, Background = Avalonia.Media.Brushes.Transparent };
        foreach (var p in BrushPresets.All)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("120,*"), Height = 40 };
            row.Children.Add(new TextBlock { Text = Loc.T("img.brush." + p.ToString().ToLowerInvariant()), VerticalAlignment = VerticalAlignment.Center, FontSize = 13 });
            var img = new Avalonia.Controls.Image { Source = PreviewBitmap(BrushPresets.Preview(p, 130, 36), 130, 36), Width = 130, Height = 36, Stretch = Avalonia.Media.Stretch.None };
            Grid.SetColumn(img, 1); row.Children.Add(img);
            list.Items.Add(new ListBoxItem { Content = row, Tag = p });
        }
        var fly = new Flyout { Content = list, Placement = PlacementMode.BottomEdgeAlignedLeft };
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is not ListBoxItem { Tag: BrushPreset p }) return;
            BrushPresets.Apply(_tools, p);
            HardnessOpt.Value = _tools.Hardness * 100;
            foreach (var (s, get) in _tipSliders) s.Value = get();
            if (_tools.Tool != ToolKind.Brush) SelectTool(ToolKind.Brush);
            fly.Hide(); list.SelectedItem = null;
        };
        _presetBtn = new Button { Content = Loc.T("img.brush.btn"), Flyout = fly, IsVisible = false };
        _presetBtn.Classes.Add("dlg");
        OptionsPanel.Children.Insert(0, _presetBtn);
        _removeBgBtn = new Button { Content = Loc.T("img.removebg"), IsVisible = false };
        _removeBgBtn.Classes.Add("dlg");
        _removeBgBtn.Click += (_, _) => { if (_doc.Active.LockAll || _doc.Active.IsGroup) { StatusText.Text = Loc.T("img.removebg.fail"); return; } _doc.RemoveBackground(Math.Max(2, _tools.FillTolerance)); StatusText.Text = Loc.T("img.removebg.done"); };
        OptionsPanel.Children.Add(_removeBgBtn);
    }

    /// <summary>RGBA non premoltiplicato → bitmap Avalonia (BGRA premoltiplicato).</summary>
    internal static Avalonia.Media.Imaging.WriteableBitmap PreviewBitmap(byte[] rgba, int w, int h)
    {
        var bmp = new Avalonia.Media.Imaging.WriteableBitmap(new Avalonia.PixelSize(w, h), new Avalonia.Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
        using var fb = bmp.Lock();
        var buf = new byte[w * h * 4];
        for (var i = 0; i < w * h; i++)
        {
            var a = rgba[i * 4 + 3];
            buf[i * 4] = (byte)(rgba[i * 4 + 2] * a / 255); buf[i * 4 + 1] = (byte)(rgba[i * 4 + 1] * a / 255); buf[i * 4 + 2] = (byte)(rgba[i * 4] * a / 255); buf[i * 4 + 3] = a;
        }
        System.Runtime.InteropServices.Marshal.Copy(buf, 0, fb.Address, buf.Length);
        return bmp;
    }
}
