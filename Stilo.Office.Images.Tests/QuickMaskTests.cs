using Stilo.Office.Images.Engine;
using Xunit;

namespace Stilo.Office.Images.Tests;

public class QuickMaskTests
{
    [Fact]
    public void ExitQuickMask_ThenUndo_RestoresPreviousSelection()
    {
        var doc = new ImageDoc(6, 6, (255, 255, 255));
        doc.SelectAll();
        var before = (byte[])doc.SelectionMask!.Clone();

        Assert.True(doc.EnterQuickMask());
        Assert.True(doc.QuickMaskActive);
        // escludo un pixel dipingendo di rosso sul livello della maschera rapida
        doc.Active.Pixels[3] = 255;
        Assert.True(doc.ExitQuickMask());
        Assert.False(doc.QuickMaskActive);
        Assert.Equal(0, doc.SelectionMask![0]);

        doc.Undo();
        Assert.Equal(before, doc.SelectionMask);
        Assert.False(doc.QuickMaskActive);
        Assert.Single(doc.Layers);
    }

    [Fact]
    public void ExitQuickMask_WithNothingExcluded_ClearsSelection()
    {
        var doc = new ImageDoc(4, 4, (255, 255, 255));
        doc.EnterQuickMask();
        doc.ExitQuickMask();
        Assert.False(doc.HasSelection);
    }
}
