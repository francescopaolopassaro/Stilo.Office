using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

// Appunti di sistema: copia/incolla di immagini con trasparenza (formato PNG, più bitmap per le app che non lo leggono).
public sealed partial class ImageEditorView
{
    private static readonly DataFormat<byte[]> PngFormat = DataFormat.CreateBytesPlatformFormat("PNG");
    private static readonly DataFormat<byte[]> PngMimeFormat = DataFormat.CreateBytesPlatformFormat("image/png");
    private byte[]? _lastClipPng;

    private async Task CopyAsync(bool merged, bool cut)
    {
        var clip = cut ? _doc.CutSelection() : _doc.CopySelection(merged);
        await WriteClipboardAsync(clip);
    }

    private async Task WriteClipboardAsync(ClipPixels clip)
    {
        try
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is not { } cb) return;
            var bmp = new WriteableBitmap(new PixelSize(clip.Width, clip.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            using (var fb = bmp.Lock())
            {
                var row = new byte[clip.Width * 4];
                for (var y = 0; y < clip.Height; y++)
                {
                    for (var x = 0; x < clip.Width; x++)
                    {
                        var s = (y * clip.Width + x) * 4; int a = clip.Rgba[s + 3];
                        row[x * 4] = (byte)(clip.Rgba[s + 2] * a / 255); row[x * 4 + 1] = (byte)(clip.Rgba[s + 1] * a / 255);
                        row[x * 4 + 2] = (byte)(clip.Rgba[s] * a / 255); row[x * 4 + 3] = (byte)a;
                    }
                    System.Runtime.InteropServices.Marshal.Copy(row, 0, fb.Address + y * fb.RowBytes, row.Length);
                }
            }
            using var ms = new MemoryStream(); bmp.Save(ms);
            var png = ms.ToArray(); _lastClipPng = png;
            var item = new DataTransferItem();
            item.Set(PngFormat, png); item.Set(PngMimeFormat, png); item.SetBitmap(bmp);
            var dt = new DataTransfer(); dt.Add(item);
            await cb.SetDataAsync(dt);
        }
        catch (Exception ex) { Report(Loc.T("img.clip.err.copy"), ex); }
    }

    private async Task PasteAsync()
    {
        try
        {
            ClipPixels? clip = null;
            if (TopLevel.GetTopLevel(this)?.Clipboard is { } cb)
            {
                var data = await cb.TryGetDataAsync();
                try
                {
                    if (data is not null)
                    {
                        var png = await data.TryGetValueAsync(PngFormat) ?? await data.TryGetValueAsync(PngMimeFormat);
                        if (png is not null)
                            clip = _lastClipPng is { } last && ImageClipboard.Pixels is { } own && last.AsSpan().SequenceEqual(png) ? own : Decode(new Bitmap(new MemoryStream(png)));
                        else if (await data.TryGetBitmapAsync() is { } bmp) clip = Decode(bmp);
                    }
                }
                finally { (data as IDisposable)?.Dispose(); }
            }
            clip ??= ImageClipboard.Pixels;
            if (clip is null) { StatusText.Text = Loc.T("img.clip.empty"); return; }
            // Immagine più grande della tela: allarga la tela (sfondo trasparente) per non tagliarla.
            if (clip.Width > _doc.Width || clip.Height > _doc.Height)
                _doc.ResizeCanvas(Math.Max(_doc.Width, clip.Width), Math.Max(_doc.Height, clip.Height), 0, 0);
            _doc.PasteAsNewLayer(clip);
        }
        catch (Exception ex) { Report(Loc.T("img.clip.err.paste"), ex); }
    }

    /// <summary>Bitmap degli appunti → pixel RGBA «straight» (l'alfa viene mantenuto), posizionati al centro.</summary>
    private static ClipPixels Decode(Bitmap bmp)
    {
        int w = bmp.PixelSize.Width, h = bmp.PixelSize.Height;
        var buf = new byte[w * h * 4];
        var hnd = System.Runtime.InteropServices.GCHandle.Alloc(buf, System.Runtime.InteropServices.GCHandleType.Pinned);
        try { bmp.CopyPixels(new PixelRect(0, 0, w, h), hnd.AddrOfPinnedObject(), buf.Length, w * 4); }
        finally { hnd.Free(); }
        for (var i = 0; i < buf.Length; i += 4)
        {
            byte b = buf[i], g = buf[i + 1], r = buf[i + 2], a = buf[i + 3];
            if (a == 0) { buf[i] = buf[i + 1] = buf[i + 2] = 0; continue; }
            if (a < 255) { r = (byte)Math.Min(255, r * 255 / a); g = (byte)Math.Min(255, g * 255 / a); b = (byte)Math.Min(255, b * 255 / a); }
            buf[i] = r; buf[i + 1] = g; buf[i + 2] = b;
        }
        return new ClipPixels(w, h, buf, -1, -1);
    }

    private void Report(string head, Exception ex)
    {
        StatusText.Text = head + " " + ex.Message;
        if (TopLevel.GetTopLevel(this) is Window top) _ = new Views.ErrorWindow(head, head, ex.Message).ShowDialog(top);
    }
}
