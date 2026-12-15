using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Runtime.Versioning;
using Stilo.Office.Images.Engine;
using Stilo.Office.Images.IO;

namespace Stilo.Office.App.Views.Images;

/// <summary>Stampa diretta dell'immagine sulla stampante di sistema (Windows, GDI+), senza passare da un PDF.</summary>
public static class ImagePrinter
{
    public static bool IsSupported => OperatingSystem.IsWindows();

    public static IReadOnlyList<string> Printers() => IsSupported ? Installed() : [];

    [SupportedOSPlatform("windows")]
    private static List<string> Installed() { var l = new List<string>(); foreach (string p in PrinterSettings.InstalledPrinters) l.Add(p); return l; }

    public static string? DefaultPrinter() => IsSupported ? DefaultName() : null;

    [SupportedOSPlatform("windows")]
    private static string? DefaultName() { var s = new PrinterSettings(); return s.IsValid ? s.PrinterName : null; }

    /// <summary>Dimensioni (mm) della carta predefinita della stampante, o null se non disponibili.</summary>
    public static (double w, double h)? PaperOf(string? printer) => IsSupported ? PaperMm(printer) : null;

    [SupportedOSPlatform("windows")]
    private static (double, double)? PaperMm(string? printer)
    {
        try
        {
            var s = new PrinterSettings(); if (!string.IsNullOrEmpty(printer)) s.PrinterName = printer;
            if (!s.IsValid) return null; var ps = s.DefaultPageSettings.PaperSize;
            var (w, h) = (ps.Width * 0.254, ps.Height * 0.254); return (Math.Min(w, h), Math.Max(w, h));
        }
        catch { return null; }
    }

    /// <summary>Invia l'immagine alla stampante. Il layout (orientamento, scala, margini) viene calcolato sulla carta reale del driver.</summary>
    public static void Print(ImageDoc doc, PrintOptions o, string? printer, int copies)
    {
        if (!IsSupported) throw new PlatformNotSupportedException();
        PrintWin(doc.Flatten(), doc.Width, doc.Height, o, printer, copies);
    }

    [SupportedOSPlatform("windows")]
    private static void PrintWin(byte[] rgba, int w, int h, PrintOptions o, string? printer, int copies)
    {
        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            var bgra = new byte[w * h * 4];
            for (var i = 0; i < w * h; i++)
            {
                int a = rgba[i * 4 + 3];   // composta su bianco: la carta è bianca
                bgra[i * 4] = (byte)((rgba[i * 4 + 2] * a + 255 * (255 - a)) / 255); bgra[i * 4 + 1] = (byte)((rgba[i * 4 + 1] * a + 255 * (255 - a)) / 255);
                bgra[i * 4 + 2] = (byte)((rgba[i * 4] * a + 255 * (255 - a)) / 255); bgra[i * 4 + 3] = 255;
            }
            System.Runtime.InteropServices.Marshal.Copy(bgra, 0, bd.Scan0, bgra.Length);
        }
        finally { bmp.UnlockBits(bd); }

        using var pd = new PrintDocument { DocumentName = "Stilo Immagini" };
        if (!string.IsNullOrEmpty(printer)) pd.PrinterSettings.PrinterName = printer;
        if (!pd.PrinterSettings.IsValid) throw new InvalidOperationException(Stilo.Office.Core.Loc.T("img.print.noprinter"));
        pd.PrinterSettings.Copies = (short)Math.Clamp(copies, 1, 99);
        pd.OriginAtMargins = false;
        // carta e orientamento scelti dal layout; se il driver rifiuta il formato resta quello predefinito
        var plan = PdfExport.Layout(w, h, o);
        try
        {
            if (!o.PaperFromImage && !o.UsePrinterPaper) pd.DefaultPageSettings.PaperSize = new PaperSize("Custom", (int)Math.Round(Math.Min(o.PaperWidthMm, o.PaperHeightMm) / 0.254), (int)Math.Round(Math.Max(o.PaperWidthMm, o.PaperHeightMm) / 0.254));
        }
        catch { }
        pd.DefaultPageSettings.Landscape = plan.PageW > plan.PageH;
        pd.PrintPage += (_, e) =>
        {
            var pb = e.PageBounds;   // centesimi di pollice, orientamento già applicato
            var real = new PrintOptions
            {
                PaperWidthMm = pb.Width * 0.254, PaperHeightMm = pb.Height * 0.254, Landscape = pb.Width > pb.Height, MarginMm = o.MarginMm, Fit = o.Fit, Dpi = o.Dpi, Center = o.Center,
                PaperFromImage = false,
            };
            var p = PdfExport.Layout(w, h, real); double k = 100.0 / 72;   // punti → centesimi di pollice
            var g = e.Graphics!; g.TranslateTransform(-e.PageSettings.HardMarginX, -e.PageSettings.HardMarginY);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.SetClip(new RectangleF((float)(p.ClipX * k), (float)((p.PageH - p.ClipY - p.ClipH) * k), (float)(p.ClipW * k), (float)(p.ClipH * k)));
            g.DrawImage(bmp, new RectangleF((float)(p.X * k), (float)((p.PageH - p.Y - p.H) * k), (float)(p.W * k), (float)(p.H * k)));
            e.HasMorePages = false;
        };
        pd.Print();
    }
}
