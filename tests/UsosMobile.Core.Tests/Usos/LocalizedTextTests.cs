using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Tests.Usos;

public class LocalizedTextTests
{
    [Theory]
    [InlineData("Semestr zimowy", "Winter semester", "pl", "Semestr zimowy")]
    [InlineData("Semestr zimowy", "Winter semester", "en", "Winter semester")]
    [InlineData("Semestr zimowy", "Winter semester", "EN", "Winter semester")]
    [InlineData("Semestr zimowy", "", "en", "Semestr zimowy")]
    [InlineData("", "Winter semester", "pl", "Winter semester")]
    [InlineData("Semestr zimowy", "Winter semester", "de", "Semestr zimowy")]
    public void Get_TekstWJezykuAlboWDrugim(string pl, string en, string language, string expected)
    {
        Assert.Equal(expected, new LocalizedText(pl, en).Get(language));
    }
}
