using Stilo.Office.Images.Engine;
using Xunit;

namespace Stilo.Office.Images.Tests;

public class ImageDocTests
{
    [Fact]
    public void NewWhiteDocument_FlattensToWhite()
    {
        var doc = new ImageDoc(4, 3, (255, 255, 255));
        var rgba = doc.Flatten();
        Assert.Equal(4 * 3 * 4, rgba.Length);
        Assert.All(Enumerable.Range(0, 12), i => Assert.Equal(255, rgba[i * 4 + 3]));
        Assert.Equal(255, rgba[0]);
    }

    [Fact]
    public void AddLayer_ThenUndo_RestoresLayerCount()
    {
        var doc = new ImageDoc(8, 8, true);
        var before = doc.Layers.Count;
        doc.AddLayer();
        Assert.Equal(before + 1, doc.Layers.Count);
        Assert.True(doc.CanUndo);
        doc.Undo();
        Assert.Equal(before, doc.Layers.Count);
        Assert.True(doc.CanRedo);
        doc.Redo();
        Assert.Equal(before + 1, doc.Layers.Count);
    }

    [Fact]
    public void DuplicateAndDeleteLayer_Work()
    {
        var doc = new ImageDoc(8, 8, true);
        doc.DuplicateLayer();
        Assert.Equal(2, doc.Layers.Count);
        doc.DeleteLayer();
        Assert.Single(doc.Layers);
    }

    [Fact]
    public void Opacity_Zero_HidesLayerInFlatten()
    {
        var doc = new ImageDoc(2, 2, (10, 20, 30));
        doc.SetOpacity(doc.Layers[0], 0);
        var rgba = doc.Flatten();
        Assert.Equal(0, rgba[3]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResizeCanvas_OnEmptyOrTransparentDocument_DoesNotThrow(bool transparent)
    {
        var doc = new ImageDoc(10, 10, transparent);
        doc.ResizeCanvas(20, 5);
        Assert.Equal(20, doc.Width);
        Assert.Equal(5, doc.Height);
        Assert.All(doc.Layers, l => { Assert.Equal(20, l.Width); Assert.Equal(5, l.Height); });
        doc.Undo();
        Assert.Equal(10, doc.Width);
    }

    [Fact]
    public void ResizeCanvas_WithActiveSelection_DoesNotThrow()
    {
        var doc = new ImageDoc(10, 10, (255, 255, 255));
        doc.SelectAll();
        doc.ResizeCanvas(14, 14);
        Assert.Equal(14, doc.Width);
    }

    [Fact]
    public void SelectAll_SetsMaskOfCanvasSize()
    {
        var doc = new ImageDoc(5, 4, true);
        doc.SelectAll();
        Assert.True(doc.HasSelection);
        Assert.Equal(20, doc.SelectionMask!.Length);
        Assert.All(doc.SelectionMask, b => Assert.Equal(255, b));
    }
}
