using Stilo.Office.Images.Engine;
using Stilo.Office.Images.IO;
using Xunit;

namespace Stilo.Office.Images.Tests;

public class Round2Tests
{
    private static string Temp(string ext) => Path.Combine(Path.GetTempPath(), "stilo-r2-" + Guid.NewGuid().ToString("N") + ext);

    [Fact]
    public void EditableFill_CanBeUpdated_AndSurvivesSip()
    {
        var doc = new ImageDoc(4, 4, (255, 255, 255));
        var l = doc.AddEditableFill("solid", (10, 20, 30), (0, 0, 0));
        Assert.Equal(10, l.Pixels[0]);
        Assert.True(doc.UpdateFillLayer(l, "solid", (200, 100, 50), (0, 0, 0), 90, 8));
        Assert.Equal(200, l.Pixels[0]);
        var path = Temp(".sip");
        try
        {
            ImageIO.Save(doc, path);
            var back = ImageIO.Load(path);
            var f = ImageDoc.ReadFill(back.Layers[1]);
            Assert.NotNull(f);
            Assert.Equal((byte)200, f!.Value.c1.r);
            Assert.Null(ImageDoc.ReadFill(back.Layers[0]));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
        doc.Undo();
        Assert.Equal(10, doc.Layers[1].Pixels[0]);
    }

    [Fact]
    public void UpdateFill_OnNormalLayer_IsRefused()
    {
        var doc = new ImageDoc(3, 3, (1, 1, 1));
        Assert.False(doc.UpdateFillLayer(doc.Layers[0], "solid", (0, 0, 0), (0, 0, 0), 0, 1));
    }

    [Fact]
    public void LinkLayers_MoveTogether_AndSurviveSip()
    {
        var doc = new ImageDoc(10, 10, true); doc.AddLayer(); doc.AddLayer();
        Assert.False(doc.LinkLayers([0]));
        Assert.True(doc.LinkLayers([0, 2]));
        Assert.Equal(2, doc.LinkedWith(doc.Layers[0]).Count);
        Assert.Single(doc.LinkedWith(doc.Layers[1]));

        var tools = new ToolController(doc) { Tool = ToolKind.Move };
        doc.ActiveIndex = 0; doc.Layers[0].Pixels[(1 * 10 + 1) * 4 + 3] = 255; doc.Layers[2].Pixels[(1 * 10 + 1) * 4 + 3] = 255;
        tools.Down(1, 1); tools.Move(4, 3); tools.Up();
        Assert.Equal(255, doc.Layers[0].Pixels[(3 * 10 + 4) * 4 + 3]);
        Assert.Equal(255, doc.Layers[2].Pixels[(3 * 10 + 4) * 4 + 3]);

        var path = Temp(".sip");
        try { ImageIO.Save(doc, path); var b = ImageIO.Load(path); Assert.Equal(b.Layers[0].LinkId, b.Layers[2].LinkId); Assert.NotEqual(0, b.Layers[0].LinkId); }
        finally { if (File.Exists(path)) File.Delete(path); }

        Assert.True(doc.UnlinkLayers([0]));
        Assert.All(doc.Layers, l => Assert.Equal(0, l.LinkId));
    }

    [Fact]
    public void Comps_SaveApplyAndPersist()
    {
        var doc = new ImageDoc(4, 4, true); doc.AddLayer();
        Assert.True(doc.SaveComp("A"));
        doc.Layers[0].Visible = false; doc.Layers[1].Opacity = 0.25;
        Assert.True(doc.SaveComp("B"));
        Assert.True(doc.ApplyComp("A"));
        Assert.True(doc.Layers[0].Visible); Assert.Equal(1, doc.Layers[1].Opacity);
        var path = Temp(".sip");
        try
        {
            ImageIO.Save(doc, path);
            var b = ImageIO.Load(path);
            Assert.Equal(2, b.Comps.Count);
            Assert.True(b.ApplyComp("B"));
            Assert.False(b.Layers[0].Visible); Assert.Equal(0.25, b.Layers[1].Opacity, 3);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
        Assert.False(doc.ApplyComp("zzz"));
        Assert.True(doc.DeleteComp("A"));
    }

    [Fact]
    public void WebExport_JpegQualityChangesSize_AndMaxWidthShrinks()
    {
        var doc = new ImageDoc(64, 48, (0, 0, 0));
        var rnd = new Random(1); var px = doc.Layers[0].Pixels;
        for (var i = 0; i < px.Length; i += 4) { px[i] = (byte)rnd.Next(256); px[i + 1] = (byte)rnd.Next(256); px[i + 2] = (byte)rnd.Next(256); px[i + 3] = 255; }
        var hi = WebExport.Encode(doc, WebFormat.Jpeg, 95);
        var lo = WebExport.Encode(doc, WebFormat.Jpeg, 10);
        Assert.True(lo.Length < hi.Length);
        var small = WebExport.Encode(doc, WebFormat.Png, maxWidth: 16);
        var path = Temp(".png"); File.WriteAllBytes(path, small);
        try { var d = ImageIO.Load(path); Assert.Equal(16, d.Width); Assert.Equal(12, d.Height); }
        finally { File.Delete(path); }
        var same = WebExport.Encode(doc, WebFormat.Png, maxWidth: 500);
        File.WriteAllBytes(path, same);
        try { Assert.Equal(64, ImageIO.Load(path).Width); } finally { File.Delete(path); }
    }

    [Fact]
    public void Batch_ConvertsFiles_AndReportsFailures()
    {
        var dir = Path.Combine(Path.GetTempPath(), "stilo-batch-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try
        {
            var a = Path.Combine(dir, "a.png"); var bad = Path.Combine(dir, "bad.png");
            ImageIO.Save(new ImageDoc(40, 20, (5, 6, 7)), a); File.WriteAllText(bad, "non è un'immagine");
            var r = WebExport.Batch([a, bad], Path.Combine(dir, "out"), WebFormat.Jpeg, 80, 20);
            Assert.Equal(1, r.Done); Assert.Single(r.Failed);
            var o = ImageIO.Load(Path.Combine(dir, "out", "a.jpg"));
            Assert.Equal(20, o.Width); Assert.Equal(10, o.Height);
        }
        finally { Directory.Delete(dir, true); }
    }
}
