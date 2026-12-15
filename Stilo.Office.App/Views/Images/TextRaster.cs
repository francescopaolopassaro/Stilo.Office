using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Stilo.Office.App.Views.Images;

/// <summary>
/// Parametri di un livello di testo. Vengono salvati nel livello (stringa JSON) per poterlo riaprire e modificare.
/// </summary>
public sealed record TextSpec
{
    public string Text { get; init; } = "";
    public string Font { get; init; } = "Segoe UI";
    public double Size { get; init; } = 48;
    public bool Bold { get; init; }
    public bool Italic { get; init; }
    public bool Underline { get; init; }
    public bool Strike { get; init; }
    public bool AllCaps { get; init; }
    /// <summary>0 sinistra, 1 centro, 2 destra, 3 giustificato.</summary>
    public int Align { get; init; }
    /// <summary>Interlinea in % (100 = automatica).</summary>
    public double LineHeight { get; init; } = 100;
    /// <summary>Spaziatura tra le lettere in pixel.</summary>
    public double Spacing { get; init; }
    /// <summary>Rientro della prima riga di ogni paragrafo, in pixel.</summary>
    public double Indent { get; init; }
    /// <summary>Larghezza del riquadro di testo (0 = nessun a capo automatico).</summary>
    public double Width { get; init; }
    public byte R { get; init; }
    public byte G { get; init; }
    public byte B { get; init; }
    public bool Outline { get; init; }
    public double OutlineWidth { get; init; } = 2;
    public byte OR { get; init; } = 255;
    public byte OG { get; init; } = 255;
    public byte OB { get; init; } = 255;
    /// <summary>Posizione dell'angolo in alto a sinistra del testo nell'immagine.</summary>
    public int X { get; init; }
    public int Y { get; init; }
    /// <summary>Ingombro del testo (senza margine del bordo), per riconoscere il clic.</summary>
    public int W { get; init; }
    public int H { get; init; }

    public string ToJson() => System.Text.Json.JsonSerializer.Serialize(this);
    public static TextSpec? FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return System.Text.Json.JsonSerializer.Deserialize<TextSpec>(json); } catch (System.Text.Json.JsonException) { return null; }
    }
}

/// <summary>Risultato della rasterizzazione: pixel RGBA straight con la posizione e le misure del testo.</summary>
internal sealed record TextRender(int X, int Y, int Width, int Height, byte[] Rgba, int TextW, int TextH);

/// <summary>Rasterizza un testo in un buffer RGBA straight con Avalonia (il motore immagini resta senza dipendenze UI).</summary>
internal static class TextRaster
{
    private static TextLayout Layout(TextSpec s, IBrush brush)
    {
        var face = new Typeface(new FontFamily(s.Font), s.Italic ? FontStyle.Italic : FontStyle.Normal, s.Bold ? FontWeight.Bold : FontWeight.Normal);
        var text = s.AllCaps ? s.Text.ToUpperInvariant() : s.Text;
        if (s.Indent > 0)    // rientro della prima riga: spazi «em» all'inizio di ogni paragrafo
        {
            var n = Math.Max(1, (int)Math.Round(s.Indent / Math.Max(1, s.Size)));
            var pad = new string(' ', n);
            text = pad + text.Replace("\n", "\n" + pad);
        }
        var deco = new TextDecorationCollection();
        if (s.Underline) deco.Add(new TextDecoration { Location = TextDecorationLocation.Underline });
        if (s.Strike) deco.Add(new TextDecoration { Location = TextDecorationLocation.Strikethrough });
        var align = s.Align switch { 1 => TextAlignment.Center, 2 => TextAlignment.Right, 3 => TextAlignment.Justify, _ => TextAlignment.Left };
        return new TextLayout(text, face, s.Size, brush, align, s.Width > 0 ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming.None, deco,
            FlowDirection.LeftToRight, s.Width > 0 ? s.Width : double.PositiveInfinity, double.PositiveInfinity,
            Math.Abs(s.LineHeight - 100) < 0.5 ? double.NaN : s.Size * 1.25 * s.LineHeight / 100.0, s.Spacing, 0, null, null);
    }

    public static TextRender? Render(TextSpec s)
    {
        if (string.IsNullOrEmpty(s.Text)) return null;
        var fill = new SolidColorBrush(Color.FromRgb(s.R, s.G, s.B));
        var main = Layout(s, fill);
        var tw = (int)Math.Ceiling(Math.Max(main.Width, s.Width > 0 ? s.Width : 0)); var th = (int)Math.Ceiling(main.Height);
        var pad = (s.Outline ? (int)Math.Ceiling(s.OutlineWidth) : 0) + 2;
        int w = tw + pad * 2, h = th + pad * 2;
        if (w < 1 || h < 1 || (long)w * h > 60_000_000) return null;
        using var rtb = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
        using (var ctx = rtb.CreateDrawingContext())
        using (ctx.PushRenderOptions(new RenderOptions { TextRenderingMode = TextRenderingMode.Antialias, EdgeMode = EdgeMode.Antialias }))
        {
            if (s.Outline && s.OutlineWidth > 0)
            {
                // Bordo: il testo viene timbrato attorno al contorno in cerchi concentrici, poi il riempimento sta sopra.
                var stroke = Layout(s, new SolidColorBrush(Color.FromRgb(s.OR, s.OG, s.OB)));
                for (var ring = 1; ring <= Math.Ceiling(s.OutlineWidth); ring++)
                {
                    var r = Math.Min(ring, s.OutlineWidth);
                    var steps = Math.Max(12, (int)(r * 10));
                    for (var i = 0; i < steps; i++)
                    {
                        var a = 2 * Math.PI * i / steps;
                        stroke.Draw(ctx, new Point(pad + Math.Cos(a) * r, pad + Math.Sin(a) * r));
                    }
                }
            }
            main.Draw(ctx, new Point(pad, pad));
        }
        var buf = new byte[w * h * 4];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(buf, System.Runtime.InteropServices.GCHandleType.Pinned);
        try { rtb.CopyPixels(new PixelRect(0, 0, w, h), handle.AddrOfPinnedObject(), buf.Length, w * 4); }
        finally { handle.Free(); }
        // BGRA premoltiplicato → RGBA straight.
        for (var i = 0; i < buf.Length; i += 4)
        {
            byte b = buf[i], g = buf[i + 1], r = buf[i + 2], a = buf[i + 3];
            if (a == 0) { buf[i] = buf[i + 1] = buf[i + 2] = 0; continue; }
            buf[i] = (byte)Math.Min(255, r * 255 / a); buf[i + 1] = (byte)Math.Min(255, g * 255 / a); buf[i + 2] = (byte)Math.Min(255, b * 255 / a);
        }
        return new TextRender(s.X - pad, s.Y - pad, w, h, buf, tw, th);
    }
}
