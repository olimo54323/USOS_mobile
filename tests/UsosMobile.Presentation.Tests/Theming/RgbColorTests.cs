using UsosMobile.Presentation.Theming;

namespace UsosMobile.Presentation.Tests.Theming;

public class RgbColorTests
{
    [Theory]
    [InlineData("#1A2B3C")]
    [InlineData("1A2B3C")]
    [InlineData("#1a2b3c")]
    public void Parse_ValidHex_ReturnsChannels(string hex)
    {
        var color = RgbColor.Parse(hex);

        Assert.Equal(new RgbColor(0x1A, 0x2B, 0x3C), color);
    }

    [Theory]
    [InlineData("")]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("#GGGGGG")]
    public void Parse_InvalidHex_Throws(string hex)
    {
        Assert.Throws<FormatException>(() => RgbColor.Parse(hex));
    }

    [Fact]
    public void ToString_ReturnsUppercaseHashFormat()
    {
        Assert.Equal("#1A2B3C", new RgbColor(0x1A, 0x2B, 0x3C).ToString());
    }

    [Fact]
    public void ContrastRatio_BlackOnWhite_Is21()
    {
        var ratio = RgbColor.ContrastRatio(RgbColor.Parse("#000000"), RgbColor.Parse("#FFFFFF"));

        Assert.Equal(21.0, ratio, precision: 2);
    }

    [Fact]
    public void ContrastRatio_SameColor_Is1()
    {
        var color = RgbColor.Parse("#6750A4");

        Assert.Equal(1.0, RgbColor.ContrastRatio(color, color), precision: 2);
    }

    [Fact]
    public void ContrastRatio_IsSymmetric()
    {
        var a = RgbColor.Parse("#6750A4");
        var b = RgbColor.Parse("#FFFFFF");

        Assert.Equal(RgbColor.ContrastRatio(a, b), RgbColor.ContrastRatio(b, a), precision: 6);
    }

    // Znany przypadek graniczny WCAG: #767676 to najjaśniejszy szary spełniający 4.5:1 na białym.
    [Fact]
    public void ContrastRatio_GreyOnWhite_MatchesWcagBoundary()
    {
        var white = RgbColor.Parse("#FFFFFF");

        Assert.True(RgbColor.ContrastRatio(RgbColor.Parse("#767676"), white) >= 4.5);
        Assert.True(RgbColor.ContrastRatio(RgbColor.Parse("#777777"), white) < 4.5);
    }
}
