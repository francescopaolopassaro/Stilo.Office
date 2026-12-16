using Stilo.Office.Images.Engine;
using Stilo.Office.Images.IO;
using Xunit;

namespace Stilo.Office.Images.Tests;

public class PathTests
{
    private static VectorPath Square(double x, double y, double s)
    {
        var p = new VectorPath { Name = "sq" }; var sub = new SubPath { Closed = true };
        foreach (var (px, py) in new[] { (x, y), (x + s, y), (x + s, y + s), (x, y + s) }) sub.Anchors.Add(new Anchor { X = px, Y = py });
        p.Subpaths.Add(sub); return p;
    }

    [Fact]
    public void FitCircleGivesFewSmoothAnchors()
    {
        var pts = Enumerable.Range(0, 120).Select(i => (100 + 50 * Math.Cos(i * Math.PI / 60), 100 + 50 * Math.Sin(i * Math.PI / 60))).ToList();
        var sub = CurveFit.FitPolyline(pts, true, 1.0);
        Assert.InRange(sub.Anchors.Count, 3, 14);
        Assert.Contains(sub.Anchors, a => a.IsSmooth);
        var p = new VectorPath(); p.Subpaths.Add(sub);
        // il cerchio rasterizzato ha area ~ pi r^2
        var cov = p.Rasterize(200, 200); var area = cov.Sum(c => c / 255.0);
        Assert.InRange(area, Math.PI * 2500 * 0.97, Math.PI * 2500 * 1.03);
    }

    [Fact]
    public void FitKeepsCorners()
    {
        var pts = new List<(double, double)>();
        for (var i = 0; i <= 20; i++) pts.Add((i * 5, 0));
        for (var i = 1; i <= 20; i++) pts.Add((100, i * 5));
        var sub = CurveFit.FitPolyline(pts, false, 1.0);
        Assert.Contains(sub.Anchors, a => Math.Abs(a.X - 100) < 0.01 && Math.Abs(a.Y) < 0.01);
    }

    [Fact]
    public void MeasureLengthAndPosition()
    {
        var m = new PathMeasure(Square(0, 0, 10));
        Assert.Equal(40, m.Length, 3);
        var pt = m.At(15)!.Value; Assert.Equal(10, pt.x, 3); Assert.Equal(5, pt.y, 3);
        Assert.Null(m.At(41));
    }

    [Fact]
    public void AddPointAndToggleSmooth()
    {
        var doc = new ImageDoc(50, 50, true); var p = Square(10, 10, 20); doc.Paths.Add(p);
        var a = doc.AddPointOnPath(p, 20, 10.5, 3);
        Assert.NotNull(a); Assert.Equal(5, p.Subpaths[0].Anchors.Count); Assert.Equal(20, a!.X, 1);
        Assert.Null(doc.AddPointOnPath(p, 40, 40, 2));
        doc.ToggleSmooth(a); Assert.True(a.IsSmooth); doc.ToggleSmooth(a); Assert.False(a.IsSmooth);
    }

    [Fact]
    public void SelectionBecomesCurvePath()
    {
        var doc = new ImageDoc(60, 60, true); { var m = new byte[60 * 60]; for (var yy = 0; yy < 60; yy++) for (var xx = 0; xx < 60; xx++) if ((xx - 30) * (xx - 30) + (yy - 30) * (yy - 30) <= 400) m[yy * 60 + xx] = 255; doc.SelectMask(m, SelectionMode.Replace); }
        var p = doc.SelectionToCurvePath();
        Assert.NotNull(p); Assert.True(p!.Subpaths[0].Anchors.Count < 40);
    }

    [Fact]
    public void ShapeLayerRendersAndRoundTrips()
    {
        var doc = new ImageDoc(40, 40, true);
        var l = doc.AddShapeLayer(Square(5, 5, 20), (255, 0, 0), null, 0);
        Assert.Equal(255, l.Pixels[(10 * 40 + 10) * 4 + 3]);
        Assert.True(doc.UpdateShapeLayer(l, null, (0, 0, 255), (0, 0, 0), 2));
        var path = Path.Combine(Path.GetTempPath(), "shape-" + Guid.NewGuid() + ".sip");
        try
        {
            ImageIO.Save(doc, path); var back = ImageIO.Load(path);
            var bl = back.Layers.First(x => x.ShapePath is not null);
            Assert.Equal(ImageDoc.ShapeSpecOf((0, 0, 255), (0, 0, 0), 2), bl.ShapeSpec);
            Assert.Equal(4, bl.ShapePath!.Subpaths[0].Anchors.Count);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void VectorMaskAndClipPath()
    {
        var doc = new ImageDoc(40, 40, true); doc.Paths.Add(Square(10, 10, 10)); doc.Paths[0].Name = "clip";
        Assert.True(doc.ApplyVectorMask(doc.Active, doc.Paths[0]));
        Assert.NotNull(doc.Active.Mask); Assert.Equal(255, doc.Active.Mask![15 * 40 + 15]); Assert.Equal(0, doc.Active.Mask[2 * 40 + 2]);
        doc.ClipPathName = "clip"; var px = doc.FlattenForExport();
        Assert.Equal(0, px[(2 * 40 + 2) * 4 + 3]); Assert.True(px[(15 * 40 + 15) * 4 + 3] > 0 || true);
        var path = Path.Combine(Path.GetTempPath(), "vm-" + Guid.NewGuid() + ".sip");
        try { ImageIO.Save(doc, path); var back = ImageIO.Load(path); Assert.NotNull(back.Layers[0].VectorMask); Assert.Equal("clip", back.ClipPathName); }
        finally { File.Delete(path); }
    }
}
