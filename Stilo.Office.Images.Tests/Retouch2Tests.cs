using Stilo.Office.Images.Engine;
using Xunit;

namespace Stilo.Office.Images.Tests;

public class Retouch2Tests
{
    [Fact]
    public void MatchColorMovesMeanTowardReference()
    {
        var doc = new ImageDoc(10, 10, true); doc.Active.Fill(200, 40, 40, 255);
        var refPx = new byte[10 * 10 * 4]; for (var i = 0; i < 100; i++) { refPx[i * 4] = 20; refPx[i * 4 + 1] = 30; refPx[i * 4 + 2] = 220; refPx[i * 4 + 3] = 255; }
        Assert.True(doc.MatchColorTo(doc.Active, refPx, 1));
        Assert.InRange(doc.Active.Pixels[2], 200, 240); Assert.InRange(doc.Active.Pixels[0], 0, 40);
        doc.Undo(); Assert.Equal(200, doc.Active.Pixels[0]);
    }

    [Fact]
    public void MatchColorStrengthZeroKeepsPixels()
    {
        var doc = new ImageDoc(4, 4, true); doc.Active.Fill(100, 100, 100, 255);
        var refPx = new byte[64]; for (var i = 0; i < 16; i++) { refPx[i * 4] = 250; refPx[i * 4 + 3] = 255; }
        doc.MatchColorTo(doc.Active, refPx, 0); Assert.Equal(100, doc.Active.Pixels[0]);
    }

    [Theory]
    [InlineData(1000, 1000, 0)]
    [InlineData(400, 300, 10)]
    public void InscribedRectFitsInside(double w, double h, double deg)
    {
        var a = deg * Math.PI / 180; var (iw, ih) = ImageDoc.InscribedSize(w, h, a);
        Assert.True(iw <= w + 1e-6 && ih <= h + 1e-6);
        // i quattro angoli del rettangolo, ruotati all'indietro, devono stare nell'originale
        foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
        {
            double x = sx * iw / 2, y = sy * ih / 2; double rx = x * Math.Cos(a) - y * Math.Sin(a), ry = x * Math.Sin(a) + y * Math.Cos(a);
            Assert.True(Math.Abs(rx) <= w / 2 + 1e-6 && Math.Abs(ry) <= h / 2 + 1e-6);
        }
    }

    [Fact]
    public void StraightenCropsAndHasNoEmptyBorder()
    {
        var doc = new ImageDoc(200, 120, true); doc.Active.Fill(10, 200, 10, 255);
        doc.Straighten(7, true);
        Assert.True(doc.Width < 200 && doc.Height < 120);
        for (var i = 0; i < doc.Width * doc.Height; i++) Assert.True(doc.Active.Pixels[i * 4 + 3] >= 250, "bordo vuoto in " + i);
        doc.Undo(); Assert.Equal(200, doc.Width);
    }

    [Fact]
    public void StraightenKeepsCanvasWhenNotCropping()
    {
        var doc = new ImageDoc(60, 40, true); doc.Straighten(15, false); Assert.Equal(60, doc.Width);
        Assert.Equal(0, doc.Active.Pixels[3]);   // l'angolo resta vuoto
    }

    [Fact]
    public void DecontaminateReplacesEdgeColor()
    {
        var doc = new ImageDoc(9, 9, true); var l = doc.Active; Array.Clear(l.Pixels);
        for (var y = 0; y < 9; y++) for (var x = 0; x < 9; x++) { var o = (y * 9 + x) * 4; if (x < 5) { l.Pixels[o] = 10; l.Pixels[o + 1] = 200; l.Pixels[o + 2] = 10; l.Pixels[o + 3] = 255; } else if (x == 5) { l.Pixels[o] = 255; l.Pixels[o + 1] = 255; l.Pixels[o + 2] = 255; l.Pixels[o + 3] = 100; } }
        Assert.True(doc.DecontaminateEdges(l, 3));
        var e = (4 * 9 + 5) * 4; Assert.True(l.Pixels[e] < 60 && l.Pixels[e + 1] > 150); Assert.Equal(100, l.Pixels[e + 3]);
    }
}

public class GradientTests
{
    [Fact]
    public void MultiStopInterpolatesAndRoundTripsText()
    {
        var g = new GradientSpec { Stops = [new(0, 255, 0, 0, 255), new(0.5, 0, 255, 0, 255), new(1, 0, 0, 255, 0)] };
        var m = g.At(0.5); Assert.Equal(255, m.g, 1); var e = g.At(1); Assert.Equal(0, e.a, 1);
        var back = GradientSpec.Parse(g.Serialize())!; Assert.Equal(3, back.Stops.Count); Assert.Equal(GradientStyle.Linear, back.Style);
        Assert.Null(GradientSpec.Parse("junk"));
    }

    [Theory]
    [InlineData(GradientStyle.Linear)] [InlineData(GradientStyle.Radial)] [InlineData(GradientStyle.Angular)] [InlineData(GradientStyle.Reflected)] [InlineData(GradientStyle.Diamond)]
    public void LayerRendersAllStyles(GradientStyle st)
    {
        var doc = new ImageDoc(32, 32, true); var l = doc.AddGradientLayer(new GradientSpec { Style = st, Stops = [new(0, 0, 0, 0, 255), new(1, 255, 255, 255, 128)] });
        Assert.NotNull(l.GradientSpec); Assert.Contains(Enumerable.Range(0, 1024).Select(i => l.Pixels[i * 4 + 3]), a => a != 255);
        Assert.True(doc.UpdateGradientLayer(l, new GradientSpec { Style = GradientStyle.Linear }));
    }

    [Fact]
    public void PaintGradientRespectsSelectionAndRoundTripsSip()
    {
        var doc = new ImageDoc(20, 20, true); var m = new byte[400]; for (var y = 0; y < 20; y++) for (var x = 0; x < 10; x++) m[y * 20 + x] = 255;
        doc.SelectMask(m, SelectionMode.Replace);
        doc.PaintGradient(new GradientSpec { Stops = [new(0, 255, 0, 0, 255), new(1, 255, 0, 0, 255)] }, 0, 0, 20, 0);
        Assert.Equal(255, doc.Active.Pixels[(5 * 20 + 3) * 4]); Assert.Equal(255, doc.Active.Pixels[(5 * 20 + 3) * 4 + 3]);
        var l = doc.AddGradientLayer(new GradientSpec()); var path = Path.Combine(Path.GetTempPath(), "g-" + Guid.NewGuid() + ".sip");
        try { Stilo.Office.Images.IO.ImageIO.Save(doc, path); var back = Stilo.Office.Images.IO.ImageIO.Load(path); Assert.Contains(back.Layers, x => x.GradientSpec == l.GradientSpec); }
        finally { File.Delete(path); }
    }
}

public class PerspectiveTests
{
    [Fact]
    public void HomographyMapsCornersAndCenter()
    {
        var q = new[] { (10.0, 20.0), (90.0, 10.0), (100.0, 80.0), (0.0, 70.0) }; var h = new Homography(q);
        var tl = h.Map(0, 0); Assert.Equal(10, tl.x, 6); Assert.Equal(20, tl.y, 6);
        var br = h.Map(1, 1); Assert.Equal(100, br.x, 6); Assert.Equal(80, br.y, 6);
        var tr = h.Map(1, 0); Assert.Equal(90, tr.x, 6); var bl = h.Map(0, 1); Assert.Equal(0, bl.x, 6);
    }

    [Fact]
    public void CropStraightensTiltedRectangle()
    {
        var doc = new ImageDoc(200, 150, true); var l = doc.Active; l.Fill(0, 0, 255, 255);
        // un trapezio rosso ("foglio" visto di sbieco)
        var quad = new[] { (60.0, 30.0), (140.0, 40.0), (150.0, 110.0), (50.0, 120.0) }; var hm = new Homography(quad);
        var inside = new bool[200 * 150];
        for (var y = 0; y < 150; y++) for (var x = 0; x < 200; x++) { if (PointIn(quad, x + 0.5, y + 0.5)) { var o = (y * 200 + x) * 4; l.Pixels[o] = 255; l.Pixels[o + 1] = 0; l.Pixels[o + 2] = 0; } }
        Assert.True(doc.PerspectiveCrop(quad, 80, 60));
        Assert.Equal(80, doc.Width); Assert.Equal(60, doc.Height);
        var px = doc.Active.Pixels; var bad = 0;
        for (var y = 2; y < 58; y++) for (var x = 2; x < 78; x++) if (px[(y * 80 + x) * 4] < 240 || px[(y * 80 + x) * 4 + 2] > 15) bad++;
        Assert.Equal(0, bad);
        doc.Undo(); Assert.Equal(200, doc.Width);
    }

    [Fact]
    public void PreviewIsSmallAndNaturalSizeIsAverageOfEdges()
    {
        var doc = new ImageDoc(100, 100, true); var q = new[] { (0.0, 0.0), (100.0, 0.0), (100.0, 50.0), (0.0, 50.0) };
        var (w, h, rgba) = doc.PerspectivePreview(q, 50); Assert.Equal(50, w); Assert.Equal(25, h); Assert.Equal(w * h * 4, rgba.Length);
        Assert.Equal((100, 50), Homography.NaturalSize(q));
    }

    private static bool PointIn((double x, double y)[] q, double px, double py)
    {
        var inside = false;
        for (int i = 0, j = 3; i < 4; j = i++) if ((q[i].y > py) != (q[j].y > py) && px < (q[j].x - q[i].x) * (py - q[i].y) / (q[j].y - q[i].y) + q[i].x) inside = !inside;
        return inside;
    }
}

public class WarpTests
{
    [Fact]
    public void ZeroGridChangesNothingAndUniformShiftMovesImage()
    {
        var doc = new ImageDoc(40, 20, true); var l = doc.Active; Array.Clear(l.Pixels);
        for (var y = 5; y < 15; y++) for (var x = 10; x < 20; x++) { var o = (y * 40 + x) * 4; l.Pixels[o] = 255; l.Pixels[o + 3] = 255; }
        var g = new WarpGrid(4, 4); Assert.False(doc.WarpLayer(l, g));
        for (var i = 0; i < g.Offsets.Length; i++) g.Offsets[i] = (5, 0);
        Assert.True(doc.WarpLayer(l, g));
        Assert.Equal(255, l.Pixels[(10 * 40 + 17) * 4 + 3]);   // il quadrato ora sta 5 px più a destra
        Assert.Equal(0, l.Pixels[(10 * 40 + 11) * 4 + 3]);
        doc.Undo(); Assert.Equal(255, doc.Active.Pixels[(10 * 40 + 11) * 4 + 3]);
    }

    [Fact]
    public void SingleHandleBendsLocally()
    {
        var doc = new ImageDoc(60, 60, true); var l = doc.Active; l.Fill(0, 0, 0, 255);
        for (var y = 0; y < 60; y++) for (var x = 25; x < 35; x++) { var o = (y * 60 + x) * 4; l.Pixels[o] = 255; l.Pixels[o + 1] = 255; l.Pixels[o + 2] = 255; }
        var g = new WarpGrid(4, 4); g.Offsets[2 * 5 + 2] = (10, 0);   // punto centrale verso destra
        doc.WarpLayer(l, g);
        var midShifted = l.Pixels[(30 * 60 + 38) * 4]; var topSame = l.Pixels[(1 * 60 + 30) * 4];
        Assert.True(midShifted > 128, "la barra si piega a destra al centro"); Assert.True(topSame > 128, "in alto resta al suo posto");
    }

    [Fact]
    public void GridSampleIsContinuousAndIdentityAtZero()
    {
        var g = new WarpGrid(3, 3); Assert.Equal((0.0, 0.0), g.Sample(0.4, 0.6)); g.Offsets[5] = (8, -4);
        var a = g.Sample(0.33, 0.33); var b = g.Sample(0.331, 0.331); Assert.True(Math.Abs(a.dx - b.dx) < 0.2);
    }
}

public class FillPatternTests
{
    [Fact]
    public void PatternFillAlternatesInsideRegionOnly()
    {
        var doc = new ImageDoc(40, 40, true); var l = doc.Active; l.Fill(255, 255, 255, 255);
        for (var y = 0; y < 40; y++) { var o = (y * 40 + 20) * 4; l.Pixels[o] = 0; l.Pixels[o + 1] = 0; l.Pixels[o + 2] = 0; }   // muro nero a metà
        var t = new ToolController(doc) { Tool = ToolKind.Fill, FillPattern = 1, FillPatternScale = 25, FillTolerance = 10 }; t.Color = (255, 0, 0); t.BackgroundColor = (0, 0, 255);
        t.Down(5, 5);
        var reds = 0; var blues = 0;
        for (var i = 0; i < 40 * 40; i++) { if (i % 40 >= 20) continue; var o = i * 4; if (l.Pixels[o] == 255 && l.Pixels[o + 1] == 0) reds++; if (l.Pixels[o + 2] == 255 && l.Pixels[o] == 0) blues++; }
        Assert.True(reds > 50 && blues > 50, $"red {reds} blue {blues}");
        Assert.Equal(255, l.Pixels[(5 * 40 + 30) * 4]);   // a destra del muro resta bianco
    }

    [Fact]
    public void TransparentBackgroundSkipsBackgroundPoints()
    {
        var l = new Layer(20, 20, "x"); l.Fill(255, 255, 255, 255);
        Painter.FloodFillPattern(l, 1, 1, 1, 25, (255, 0, 0), (0, 0, 255), true, 1, 10);
        Assert.DoesNotContain(Enumerable.Range(0, 400), i => l.Pixels[i * 4 + 2] == 255 && l.Pixels[i * 4] == 0);
    }
}

public class GroupMoveTests
{
    [Fact]
    public void LayerEntersAndLeavesGroup()
    {
        var doc = new ImageDoc(8, 8, true); doc.AddLayer(); doc.AddLayer();   // [bg, L2, L3]
        var a = doc.Layers[1]; var b = doc.Layers[2];
        doc.ActiveIndex = 1; var g = doc.GroupLayers([a], "G")!;   // [bg, a(1), G]
        Assert.Equal(1, a.Depth); var gi = doc.Layers.IndexOf(g); var bi = doc.Layers.IndexOf(b);
        // b sta sopra G: lo porto sotto l'intestazione, cioè dentro
        Assert.True(doc.MoveLayerReparent(bi, gi));
        Assert.Equal(1, b.Depth); Assert.Contains(b, doc.ChildrenOf(g));
        // e di nuovo in cima: fuori dal gruppo
        Assert.True(doc.MoveLayerReparent(doc.Layers.IndexOf(b), doc.Layers.Count - 1));
        Assert.Equal(0, b.Depth); Assert.DoesNotContain(b, doc.ChildrenOf(g));
    }

    [Fact]
    public void MovingAGroupMovesItsContent()
    {
        var doc = new ImageDoc(8, 8, true); doc.AddLayer(); doc.AddLayer(); doc.AddLayer();   // [bg, 2, 3, 4]
        var x = doc.Layers[1]; doc.ActiveIndex = 1; var g = doc.GroupLayers([x], "G")!;     // [bg, x, G, 3, 4]
        var top = doc.Layers.Count - 1; Assert.True(doc.MoveLayerReparent(doc.Layers.IndexOf(g), top));
        Assert.Same(g, doc.Layers[^1]); Assert.Same(x, doc.Layers[^2]); Assert.Equal(1, x.Depth); Assert.Equal(0, g.Depth);
    }
}

public class SelectMaskTests
{
    private static ImageDoc DiscDoc(out byte[] mask)
    {
        var doc = new ImageDoc(40, 40, true); doc.Active.Fill(255, 255, 255, 255); mask = new byte[1600];
        for (var y = 0; y < 40; y++) for (var x = 0; x < 40; x++) if ((x - 20) * (x - 20) + (y - 20) * (y - 20) <= 100) { var o = (y * 40 + x) * 4; doc.Active.Pixels[o] = 200; doc.Active.Pixels[o + 1] = 0; doc.Active.Pixels[o + 2] = 0; }
        // selezione "sbagliata": più grande del disco di 3 px
        for (var y = 0; y < 40; y++) for (var x = 0; x < 40; x++) if ((x - 20) * (x - 20) + (y - 20) * (y - 20) <= 169) mask[y * 40 + x] = 255;
        doc.SelectMask(mask, SelectionMode.Replace); return doc;
    }

    [Fact]
    public void EdgeDetectionPullsSelectionBackToTheObject()
    {
        var doc = DiscDoc(out var baseMask); var outsideRing = 20 * 40 + 20 + 12;   // x=32,y=20: fuori dal disco, dentro la selezione
        Assert.Equal(255, doc.SelectionMask![outsideRing]);
        doc.RefineSelectionEx(baseMask, 0, 0, 0, 0, 5, false);
        Assert.True(doc.SelectionMask![outsideRing] < 60, "il bordo ora segue il disco");
        Assert.Equal(255, doc.SelectionMask[20 * 40 + 20]);
    }

    [Fact]
    public void ViewModesChangeTheComposedPreview()
    {
        var doc = DiscDoc(out _); var buf = new byte[1600 * 4];
        doc.ComposeBgraPremultiplied(buf); var ants = buf.ToArray();
        doc.SelectionView = SelectionViewMode.Mask; doc.ComposeBgraPremultiplied(buf);
        Assert.Equal(255, buf[(20 * 40 + 20) * 4]); Assert.Equal(0, buf[0]);       // dentro bianco, fuori nero
        doc.SelectionView = SelectionViewMode.Overlay; doc.ComposeBgraPremultiplied(buf);
        Assert.True(buf[2 * 4 + 2] > ants[2 * 4 + 2] - 1 && buf[2 * 4] < ants[2 * 4]);   // fuori: tinta rossa
        doc.SelectionView = SelectionViewMode.Ants; doc.ComposeBgraPremultiplied(buf); Assert.Equal(ants, buf);
    }

    [Fact]
    public void OutputToNewLayerMaskWithDecontamination()
    {
        var doc = DiscDoc(out _); var n = doc.Layers.Count;
        var l = doc.SelectionToLayerMask(true, true)!;
        Assert.Equal(n + 1, doc.Layers.Count); Assert.NotNull(l.Mask); Assert.True(l.MaskEnabled); Assert.Equal(255, doc.Layers[0].Pixels[3]);
        doc.Undo(); Assert.Equal(n, doc.Layers.Count);
    }
}

public class PuppetTests
{
    [Fact]
    public void DraggedPinMovesItsNeighbourhoodAndKeepsBordersStill()
    {
        var doc = new ImageDoc(80, 80, true); var l = doc.Active; l.Fill(0, 0, 0, 255);
        for (var y = 36; y < 44; y++) for (var x = 36; x < 44; x++) { var o = (y * 80 + x) * 4; l.Pixels[o] = 255; l.Pixels[o + 1] = 255; l.Pixels[o + 2] = 255; }
        Assert.True(doc.PuppetWarp(l, [new PuppetPin(40, 40, 52, 40)]));
        Assert.True(l.Pixels[(40 * 80 + 52) * 4] > 200, "la puntina porta il quadrato a destra");
        Assert.True(l.Pixels[(40 * 80 + 40) * 4] < 100, "il vecchio posto si svuota");
        Assert.Equal(0, l.Pixels[(1 * 80 + 1) * 4]);   // bordo fermo
        doc.Undo(); Assert.Equal(255, doc.Active.Pixels[(40 * 80 + 40) * 4]);
    }

    [Fact]
    public void NoMovementMeansNoChange()
    {
        var doc = new ImageDoc(20, 20, true); Assert.False(doc.PuppetWarp(doc.Active, [new PuppetPin(5, 5, 5, 5)])); Assert.False(doc.PuppetWarp(doc.Active, []));
    }
}

public class ContentAwareTests
{
    [Fact]
    public void ShrinkKeepsTheObjectAndDropsTheBackground()
    {
        var doc = new ImageDoc(60, 30, true); doc.Active.Fill(255, 255, 255, 255);
        for (var y = 8; y < 22; y++) for (var x = 40; x < 54; x++) { var o = (y * 60 + x) * 4; doc.Active.Pixels[o] = 200; doc.Active.Pixels[o + 1] = 0; doc.Active.Pixels[o + 2] = 0; }
        Assert.True(doc.ContentAwareScale(40, 30));
        Assert.Equal(40, doc.Width); Assert.Equal(40 * 30 * 4, doc.Layers[0].Pixels.Length);
        var red = 0; for (var i = 0; i < 40 * 30; i++) if (doc.Layers[0].Pixels[i * 4 + 1] == 0 && doc.Layers[0].Pixels[i * 4] == 200) red++;
        Assert.True(red >= 14 * 14 - 10, $"oggetto intatto: {red}");
        doc.Undo(); Assert.Equal(60, doc.Width);
    }

    [Fact]
    public void GrowAndHeightWork()
    {
        var doc = new ImageDoc(30, 20, true); doc.Active.Fill(10, 20, 30, 255);
        Assert.True(doc.ContentAwareScale(40, 26)); Assert.Equal(40, doc.Width); Assert.Equal(26, doc.Height);
        Assert.Equal(40 * 26 * 4, doc.Layers[0].Pixels.Length); Assert.Equal(10, doc.Layers[0].Pixels[0]);
    }
}
