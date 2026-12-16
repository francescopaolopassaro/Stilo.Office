using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Pannello Info: istogramma (luminosità o canali), statistiche, posizione e colore sotto il cursore, dimensioni e risoluzione.</summary>
public sealed class InfoPanel : StackPanel
{
    private readonly ImageDoc _doc;
    private readonly HistogramView _hist = new() { Height = 120 };
    private readonly ComboBox _channel = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _stats = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _cursor = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _doc2 = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private bool _dirty = true;
    private ImageStats? _s;
    private byte[]? _px;

    public InfoPanel(ImageDoc doc)
    {
        _doc = doc;
        Spacing = 8;
        Margin = new Thickness(0);
        foreach (var k in new[] { "img.info.ch.luma", "img.info.ch.rgb", "img.info.ch.red", "img.info.ch.green", "img.info.ch.blue" }) _channel.Items.Add(new ComboBoxItem { Content = Loc.T(k) });
        _channel.SelectedIndex = 0;
        _channel.SelectionChanged += (_, _) => { _hist.Mode = Math.Max(0, _channel.SelectedIndex); _hist.InvalidateVisual(); };
        Children.Add(new TextBlock { Text = Loc.T("img.info.hist"), FontWeight = FontWeight.SemiBold, FontSize = 12 });
        Children.Add(_channel);
        Children.Add(new Border { Child = _hist, BorderBrush = new SolidColorBrush(Color.Parse("#D8CDB4")), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), ClipToBounds = true });
        Children.Add(_stats);
        Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.Parse("#E5DCC8")) });
        Children.Add(_cursor);
        Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.Parse("#E5DCC8")) });
        Children.Add(_doc2);
        doc.Changed += () => { _dirty = true; _px = null; };
        doc.SelectionChanged += () => _dirty = true;
        _timer.Tick += (_, _) => { if (_dirty && IsEffectivelyVisible) Recompute(); };
        AttachedToVisualTree += (_, _) => { _timer.Start(); Recompute(); };
        DetachedFromVisualTree += (_, _) => _timer.Stop();
        _cursor.Text = Loc.T("img.info.nocursor");
    }

    private void Recompute()
    {
        _dirty = false;
        try
        {
            _px = _doc.Flatten();
            _s = ImageStats.Compute(_px, _doc.SelectionMask);
            _hist.Stats = _s; _hist.InvalidateVisual();
            _stats.Text = _s.Count == 0 ? Loc.T("img.info.empty")
                : string.Format(Loc.T("img.info.stats"), _s.Count.ToString("N0"), _s.Mean.ToString("0.0"), _s.Median, _s.StdDev.ToString("0.0"))
                  + (_doc.HasSelection ? "\n" + Loc.T("img.info.insel") : "");
            var dpi = _doc.Dpi >= 1 ? string.Format(Loc.T("img.info.dpi"), _doc.Dpi.ToString("0.##")) : Loc.T("img.info.nodpi");
            _doc2.Text = string.Format(Loc.T("img.info.size"), _doc.Width, _doc.Height) + "\n" + dpi + "\n" + string.Format(Loc.T("img.info.layers"), _doc.Layers.Count);
        }
        catch (Exception ex) { _stats.Text = ex.Message; }
    }

    /// <summary>Aggiorna posizione e colore (del risultato composto) sotto il cursore.</summary>
    public void ShowCursor(int x, int y)
    {
        if (!IsEffectivelyVisible) return;
        if ((uint)x >= (uint)_doc.Width || (uint)y >= (uint)_doc.Height) { _cursor.Text = Loc.T("img.info.nocursor"); return; }
        var i = (y * _doc.Width + x) * 4;
        var f = _px ??= _doc.Flatten();
        _cursor.Text = string.Format(Loc.T("img.info.cursor"), x, y) + "\n" + string.Format(Loc.T("img.info.pixel"), f[i], f[i + 1], f[i + 2], f[i + 3])
                       + "\n#" + f[i].ToString("X2") + f[i + 1].ToString("X2") + f[i + 2].ToString("X2");
    }
}

/// <summary>Disegno dell'istogramma (luminosità, somma RGB o singolo canale).</summary>
public sealed class HistogramView : Control
{
    public ImageStats? Stats { get; set; }
    /// <summary>0 luminosità, 1 RGB sovrapposti, 2 rosso, 3 verde, 4 blu.</summary>
    public int Mode { get; set; }

    public override void Render(DrawingContext ctx)
    {
        var r = new Rect(Bounds.Size);
        ctx.FillRectangle(new SolidColorBrush(Color.Parse("#FAF8F3")), r);
        if (Stats is not { Count: > 0 } s) return;
        void Draw(int[] h, Color c)
        {
            var max = Math.Max(1, h.Max());
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(new Point(0, r.Height), true);
                for (var i = 0; i < 256; i++) g.LineTo(new Point(i / 255.0 * r.Width, r.Height - h[i] / (double)max * (r.Height - 4)));
                g.LineTo(new Point(r.Width, r.Height)); g.EndFigure(true);
            }
            ctx.DrawGeometry(new SolidColorBrush(c, 0.55), null, geo);
        }
        switch (Mode)
        {
            case 1: Draw(s.Red, Colors.Red); Draw(s.Green, Colors.Green); Draw(s.Blue, Colors.Blue); break;
            case 2: Draw(s.Red, Colors.Red); break;
            case 3: Draw(s.Green, Colors.Green); break;
            case 4: Draw(s.Blue, Colors.Blue); break;
            default: Draw(s.Luma, Color.Parse("#555555")); break;
        }
    }
}
