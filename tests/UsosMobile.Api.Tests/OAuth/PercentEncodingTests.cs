using UsosMobile.Api.OAuth;

namespace UsosMobile.Api.Tests.OAuth;

public class PercentEncodingTests
{
    [Theory]
    [InlineData("abcXYZ019", "abcXYZ019")]
    [InlineData("-._~", "-._~")]
    [InlineData(" ", "%20")]
    [InlineData("+", "%2B")]
    [InlineData("!", "%21")]
    [InlineData("%", "%25")]
    [InlineData("=&", "%3D%26")]
    [InlineData("/:?", "%2F%3A%3F")]
    [InlineData("*'()", "%2A%27%28%29")]
    [InlineData("ą", "%C4%85")]
    [InlineData("☃", "%E2%98%83")]
    [InlineData("", "")]
    public void Encode_KodujeWedlugRfc3986(string value, string expected)
    {
        Assert.Equal(expected, PercentEncoding.Encode(value));
    }

    [Fact]
    public void Encode_UzywaWielkichLiterSzesnastkowych()
    {
        // 0xFF w UTF-8 to "ÿ" = C3 BF; małe "bf" dałoby inny podpis.
        Assert.Equal("%C3%BF", PercentEncoding.Encode("ÿ"));
    }

    [Theory]
    [InlineData("a+b", "a b")]
    [InlineData("a%20b", "a b")]
    [InlineData("a%2Bb", "a+b")]
    [InlineData("%C4%85", "ą")]
    [InlineData("%253D", "%3D")]
    public void DecodeForm_DekodujePlusIProcenty(string value, string expected)
    {
        Assert.Equal(expected, PercentEncoding.DecodeForm(value));
    }
}
