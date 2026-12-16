using Stilo.Office.Images.Engine;
using Xunit;

namespace Stilo.Office.Images.Tests;

public class HistoryLimitTests
{
    [Fact]
    public void UndoDepthFollowsLimit()
    {
        var old = ImageDoc.HistoryLimit;
        try
        {
            ImageDoc.HistoryLimit = 5; var doc = new ImageDoc(8, 8, true);
            for (var i = 0; i < 12; i++) doc.Checkpoint("t" + i);
            var n = 0; while (doc.CanUndo) { doc.Undo(); n++; if (n > 50) break; }
            Assert.Equal(5, n);
        }
        finally { ImageDoc.HistoryLimit = old; }
    }
}
