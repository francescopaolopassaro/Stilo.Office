using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;
using Stilo.Office.Images.IO;

namespace Stilo.Office.App.Views.Images;

/// <summary>Anteprima di pagina che mostra dove cade l'immagine.</summary>
internal sealed class PagePreview : Control
{
    public WriteableBitmap? Bitmap { get; set; }
    public PrintPlacement P { get; set; }

    public override void Render(DrawingContext ctx)
    {
        if (P.PageW <= 0) return;
        var s = Math.Min((Bounds.Width - 12) / P.PageW, (Bounds.Height - 12) / P.PageH); if (s <= 0) return;
        double ox = (Bounds.Width - P.PageW * s) / 2, oy = (Bounds.Height - P.PageH * s) / 2;
        var page = new Rect(ox, oy, P.PageW * s, P.PageH * s);
        ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), null, page.Translate(new Vector(3, 3)));
        ctx.DrawRectangle(Brushes.White, new Pen(new SolidColorBrush(Color.Parse("#D8D2C4")), 1), page);
        var clip = new Rect(ox + P.ClipX * s, oy + (P.PageH - P.ClipY - P.ClipH) * s, P.ClipW * s, P.ClipH * s);
        ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Color.Parse("#9C7434")), 1, new DashStyle([3, 3], 0)), clip);
        if (Bitmap is null) return;
        var dest = new Rect(ox + P.X * s, oy + (P.PageH - P.Y - P.H) * s, P.W * s, P.H * s);
        using (ctx.PushClip(clip)) ctx.DrawImage(Bitmap, new Rect(0, 0, Bitmap.PixelSize.Width, Bitmap.PixelSize.Height), dest);
    }
}

/// <summary>Stampa dell'immagine: anteprima, carta, orientamento, margini e adattamento. Genera un PDF e lo manda alla stampante di sistema (o lo salva).</summary>
public sealed partial class PrintImageWindow : Window
{
    private readonly ImageDoc _doc;
    private readonly PagePreview _preview = new();

    public PrintImageWindow() : this(new ImageDoc(1, 1, true)) { }

    public PrintImageWindow(ImageDoc doc)
    {
        InitializeComponent();
        _doc = doc;
        if (doc.Dpi >= 30) DpiBox.Value = (decimal)Math.Clamp(Math.Round(doc.Dpi), 30, 1200);   // risoluzione del documento
        PaperBox.Items.Add(Loc.T("img.print.paper.image"));
        PaperBox.Items.Add(Loc.T("img.print.paper.printer"));
        foreach (var (n, _, _) in PrintOptions.Papers) PaperBox.Items.Add(n);
        PaperBox.Items.Add(Loc.T("img.print.paper.custom"));
        PaperBox.SelectedIndex = 1;
        foreach (var p in ImagePrinter.Printers()) PrinterBox.Items.Add(p);
        PrinterBox.SelectedItem = ImagePrinter.DefaultPrinter() ?? (PrinterBox.Items.Count > 0 ? PrinterBox.Items[0] : null);
        PrinterBox.SelectionChanged += (_, _) => Refresh();
        PreviewHost.Content = _preview;
        var buf = new byte[doc.Width * doc.Height * 4]; doc.ComposeBgraPremultiplied(buf);
        var bmp = new WriteableBitmap(new PixelSize(doc.Width, doc.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var fb = bmp.Lock()) System.Runtime.InteropServices.Marshal.Copy(buf, 0, fb.Address, buf.Length);
        _preview.Bitmap = bmp;
        PaperBox.SelectionChanged += (_, _) => { CustomPaperRow.IsVisible = IsCustomPaper; Refresh(); }; CustomWBox.ValueChanged += (_, _) => Refresh(); CustomHBox.ValueChanged += (_, _) => Refresh(); OrientBox.SelectionChanged += (_, _) => Refresh(); FitBox.SelectionChanged += (_, _) => Refresh();
        MarginBox.ValueChanged += (_, _) => Refresh(); DpiBox.ValueChanged += (_, _) => Refresh(); CenterBox.IsCheckedChanged += (_, _) => Refresh();
        Refresh();
    }

    /// <summary>Stampa senza finestra: A4, orientamento e scala automatici, 10 mm di margine.</summary>
    public static void QuickPrint(ImageDoc doc)
    {
        if (ImagePrinter.IsSupported) ImagePrinter.Print(doc, new PrintOptions { UsePrinterPaper = true }, null, 1);
        else SendToPrinter(doc, new PrintOptions());
    }

    internal static void SendToPrinter(ImageDoc doc, PrintOptions o)
    {
        var path = Path.Combine(Path.GetTempPath(), "stilo-image-" + Guid.NewGuid().ToString("N")[..8] + ".pdf");
        using (var fs = File.Create(path)) PdfExport.Write(fs, doc.Flatten(), doc.Width, doc.Height, o);
        try { Process.Start(new ProcessStartInfo(path) { Verb = "print", UseShellExecute = true, CreateNoWindow = true }); }
        catch { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
    }

    private bool IsCustomPaper => PaperBox.SelectedIndex == 2 + PrintOptions.Papers.Length;

    private PrintOptions Options()
    {
        var fromImage = PaperBox.SelectedIndex == 0; var usePrinter = PaperBox.SelectedIndex == 1;
        var (_, w, h) = IsCustomPaper ? ("", (double)(CustomWBox.Value ?? 210), (double)(CustomHBox.Value ?? 297)) : usePrinter ? ("", ImagePrinter.PaperOf(PrinterBox.SelectedItem as string)?.w ?? 210, ImagePrinter.PaperOf(PrinterBox.SelectedItem as string)?.h ?? 297) : PrintOptions.Papers[Math.Clamp(PaperBox.SelectedIndex - 2, 0, PrintOptions.Papers.Length - 1)];
        return new PrintOptions
        {
            PaperFromImage = fromImage, UsePrinterPaper = usePrinter, PaperWidthMm = w, PaperHeightMm = h, Landscape = OrientBox.SelectedIndex switch { 1 => false, 2 => true, _ => null },
            MarginMm = (double)(MarginBox.Value ?? 10), Dpi = (double)(DpiBox.Value ?? 96), Center = CenterBox.IsChecked == true,
            Fit = FitBox.SelectedIndex switch { 1 => PrintFit.Fill, 2 => PrintFit.Actual, _ => PrintFit.Fit },
        };
    }

    private void Refresh()
    {
        if (!IsInitialized || _preview is null) return;
        var o = Options(); _preview.P = PdfExport.Layout(_doc.Width, _doc.Height, o); _preview.InvalidateVisual();
        InfoText.Text = string.Format(Loc.T("img.print.info"), _doc.Width, _doc.Height, (_preview.P.W / 72 * 25.4).ToString("0"), (_preview.P.H / 72 * 25.4).ToString("0"));
        var dpi = PrintInfo.EffectiveDpi(_doc.Width, _preview.P);
        InfoText.Text += "\n" + string.Format(Loc.T("img.print.dpiinfo"), dpi.ToString("0")) + " — " + Loc.T(dpi >= 200 ? "img.print.q.high" : dpi >= 120 ? "img.print.q.mid" : "img.print.q.low");
    }

    private string WritePdf(string path)
    {
        using var fs = File.Create(path);
        PdfExport.Write(fs, _doc.Flatten(), _doc.Width, _doc.Height, Options());
        return path;
    }

    private async void OnPrint(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (ImagePrinter.IsSupported) ImagePrinter.Print(_doc, Options(), PrinterBox.SelectedItem as string, (int)(CopiesBox.Value ?? 1));
            else SendToPrinter(_doc, Options());
            Close(true);
        }
        catch (Exception ex) { await new Views.ErrorWindow(Loc.T("img.print.fail"), Loc.T("img.print.fail"), ex.Message).ShowDialog(this); }
    }

    private async void OnSavePdf(object? sender, RoutedEventArgs e)
    {
        try
        {
            var f = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = Loc.T("img.print.savepdf"), DefaultExtension = "pdf", SuggestedFileName = "image.pdf", FileTypeChoices = [new FilePickerFileType("PDF") { Patterns = ["*.pdf"] }] });
            if (f?.TryGetLocalPath() is { } p) { WritePdf(p); Close(true); }
        }
        catch (Exception ex) { await new Views.ErrorWindow(Loc.T("img.print.fail"), Loc.T("img.print.fail"), ex.Message).ShowDialog(this); }
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close(false);
}
