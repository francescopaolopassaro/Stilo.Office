using Stilo.Office.Images.Engine;
using Stilo.Office.Images.IO;
using Xunit;

namespace Stilo.Office.Images.Tests;

public class EngineExtrasTests
{
    private static string Temp(string ext) => Path.Combine(Path.GetTempPath(), "stilo-x-" + Guid.NewGuid().ToString("N") + ext);

    [Theory]
    [InlineData(".png")]
    [InlineData(".jpg")]
    [InlineData(".tif")]
    public void Dpi_IsWrittenAndReadBack_InFileMetadata(string ext)
    {
        var doc = new ImageDoc(8, 6, (10, 120, 240)) { Dpi = 300 };
        var path = Temp(ext);
        try
        {
            ImageIO.Save(doc, path);
            var back = ImageIO.Load(path);
            Assert.Equal(8, back.Width); Assert.Equal(6, back.Height);
            Assert.InRange(back.Dpi, 299.5, 300.5);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void Tiff_RoundTrip_KeepsPixelsAndAlpha()
    {
        var doc = new ImageDoc(3, 2, true);
        doc.Layers[0].Pixels[0] = 200; doc.Layers[0].Pixels[1] = 100; doc.Layers[0].Pixels[2] = 50; doc.Layers[0].Pixels[3] = 255;
        var path = Temp(".tiff");
        try
        {
            ImageIO.Save(doc, path);
            var back = ImageIO.Load(path);
            var px = back.Flatten();
            Assert.Equal(new byte[] { 200, 100, 50, 255 }, px[..4]);
            Assert.Equal(0, px[7]);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void Png_WithDensity_StillDecodes()
    {
        var doc = new ImageDoc(5, 5, (1, 2, 3)) { Dpi = 150 };
        var path = Temp(".png");
        try { ImageIO.Save(doc, path); Assert.Equal(1, ImageIO.Load(path).Flatten()[0]); }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void SavedSelections_SurviveSipRoundTrip()
    {
        var doc = new ImageDoc(4, 4, (255, 255, 255));
        doc.SelectAll();
        Assert.True(doc.SaveSelection("Tutto àè"));
        var path = Temp(".sip");
        try
        {
            ImageIO.Save(doc, path);
            var back = ImageIO.Load(path);
            Assert.Contains("Tutto àè", back.SavedSelections);
            Assert.All(back.GetSavedSelection("Tutto àè")!, b => Assert.Equal(255, b));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void Stats_CountOpaquePixels_AndSplitChannels()
    {
        var rgba = new byte[] { 255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 0, 0 };
        var s = ImageStats.Compute(rgba);
        Assert.Equal(2, s.Count);
        Assert.Equal(1, s.Red[255]); Assert.Equal(1, s.Green[255]); Assert.Equal(0, s.Blue[255]);
        Assert.InRange(s.Mean, 76, 150);
    }

    private static ImageDoc TwoSquares(out int a, out int b)
    {
        var doc = new ImageDoc(20, 10, true);
        doc.AddLayer(); a = 0; b = 1;
        void Fill(Layer l, int x0, int y0, int x1, int y1) { for (var y = y0; y <= y1; y++) for (var x = x0; x <= x1; x++) { var i = (y * 20 + x) * 4; l.Pixels[i] = 255; l.Pixels[i + 3] = 255; } }
        Fill(doc.Layers[0], 2, 1, 3, 2); Fill(doc.Layers[1], 10, 5, 12, 7);
        return doc;
    }

    [Fact]
    public void AlignLayers_LeftAndBottom_UseGroupBounds()
    {
        var doc = TwoSquares(out var a, out var b);
        Assert.True(doc.AlignLayers([a, b], AlignEdge.Left));
        Assert.Equal(2, doc.ContentBounds(doc.Layers[1])!.Value.x0);
        Assert.True(doc.AlignLayers([a, b], AlignEdge.Bottom));
        Assert.Equal(7, doc.ContentBounds(doc.Layers[0])!.Value.y1);
        doc.Undo(); doc.Undo();
        Assert.Equal(10, doc.ContentBounds(doc.Layers[1])!.Value.x0);
    }

    [Fact]
    public void AlignLayers_SingleLayer_CentersOnCanvas()
    {
        var doc = TwoSquares(out var a, out _);
        doc.AlignLayers([a], AlignEdge.HCenter);
        var bnd = doc.ContentBounds(doc.Layers[0])!.Value;
        Assert.InRange((bnd.x0 + bnd.x1) / 2, 9, 10);
    }

    [Fact]
    public void DistributeLayers_NeedsThree_AndSpacesCentersEvenly()
    {
        var doc = TwoSquares(out _, out _);
        Assert.False(doc.DistributeLayers([0, 1], true));
        doc.AddLayer();
        var l = doc.Layers[2]; for (var y = 0; y < 2; y++) for (var x = 4; x < 6; x++) { var i = (y * 20 + x) * 4; l.Pixels[i + 3] = 255; }
        Assert.True(doc.DistributeLayers([0, 1, 2], true));
        double C(int k) { var bd = doc.ContentBounds(doc.Layers[k])!.Value; return (bd.x0 + bd.x1) / 2.0; }
        Assert.InRange(Math.Abs((C(2) - C(0)) - (C(1) - C(2))), 0, 1.01);
    }

    [Fact]
    public void DeleteLayers_RemovesSeveral_ButKeepsOne()
    {
        var doc = new ImageDoc(4, 4, true); doc.AddLayer(); doc.AddLayer();
        Assert.False(doc.DeleteLayers([0, 1, 2]));
        Assert.True(doc.DeleteLayers([0, 2]));
        Assert.Single(doc.Layers);
        doc.Undo();
        Assert.Equal(3, doc.Layers.Count);
    }
}
