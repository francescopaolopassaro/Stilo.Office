using Stilo.Office.Images.Engine;
using Xunit;

namespace Stilo.Office.Images.Tests;

public class MaskOpsTests
{
    [Fact]
    public void Invert_FlipsEveryValue()
    {
        var r = MaskOps.Invert([0, 255, 100]);
        Assert.Equal(new byte[] { 255, 0, 155 }, r);
    }

    [Fact]
    public void Dilate_GrowsASinglePixel_ErodeShrinksItBack()
    {
        var m = new byte[25]; m[12] = 255;
        var grown = MaskOps.Dilate(m, 5, 5, 1);
        Assert.Equal(255, grown[11]);
        Assert.Equal(255, grown[7]);
        var back = MaskOps.Erode(grown, 5, 5, 1);
        Assert.Equal(255, back[12]);
        Assert.Equal(0, back[11]);
    }
}
