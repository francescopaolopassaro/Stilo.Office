using Stilo.Office.Images.Engine;
using Stilo.Office.Images.IO;
using Xunit;

namespace Stilo.Office.Images.Tests;

public class ImageIOTests
{
    private static string Temp(string ext) => Path.Combine(Path.GetTempPath(), "stilo-img-" + Guid.NewGuid().ToString("N") + ext);

    [Theory]
    [InlineData(".png")]
    [InlineData(".bmp")]
    [InlineData(".psd")]
    [InlineData(".sip")]
    public void SaveThenLoad_KeepsSizeAndPixels(string ext)
    {
        var doc = new ImageDoc(6, 5, (200, 100, 50));
        var path = Temp(ext);
        try
        {
            ImageIO.Save(doc, path);
            var back = ImageIO.Load(path);
            Assert.Equal(6, back.Width);
            Assert.Equal(5, back.Height);
            var px = back.Flatten();
            Assert.Equal(200, px[0]);
            Assert.Equal(100, px[1]);
            Assert.Equal(50, px[2]);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void SaveExtensions_ContainCommonFormats()
    {
        Assert.Contains(".png", ImageIO.SaveExtensions);
        Assert.Contains(".psd", ImageIO.SaveExtensions);
    }
}

public class DpiTests
{
    [Fact]
    public void Sip_KeepsDpi_AndDefaultsToUnset()
    {
        var doc = new ImageDoc(3, 3, (1, 2, 3));
        Assert.Equal(0, doc.Dpi);
        var path = Path.Combine(Path.GetTempPath(), "stilo-dpi-" + Guid.NewGuid().ToString("N") + ".sip");
        try
        {
            ImageIO.Save(doc, path);
            Assert.Equal(0, ImageIO.Load(path).Dpi);
            doc.Dpi = 300;
            ImageIO.Save(doc, path);
            Assert.Equal(300, ImageIO.Load(path).Dpi);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
