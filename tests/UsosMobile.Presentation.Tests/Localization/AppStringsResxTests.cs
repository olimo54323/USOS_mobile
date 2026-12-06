using System.Xml.Linq;

namespace UsosMobile.Presentation.Tests.Localization;

// Pilnuje plików tekstów aplikacji: brak tłumaczenia wychodzi w testach (i w CI), a nie na ekranie.
// Czyta pliki .resx z repozytorium jako XML – nie wymaga MAUI.
public class AppStringsResxTests
{
    private static readonly string StringsDirectory =
        Path.Combine(FindRepositoryRoot(), "src", "UsosMobile.App", "Resources", "Strings");

    [Fact]
    public void EnglishResx_HasSameKeysAsPolish()
    {
        var polish = ReadEntries("Strings.resx").Keys.Order(StringComparer.Ordinal).ToList();
        var english = ReadEntries("Strings.en.resx").Keys.Order(StringComparer.Ordinal).ToList();

        Assert.Equal(polish, english);
    }

    [Theory]
    [InlineData("Strings.resx")]
    [InlineData("Strings.en.resx")]
    public void Resx_HasNoEmptyValues(string fileName)
    {
        var empty = ReadEntries(fileName).Where(e => string.IsNullOrWhiteSpace(e.Value)).Select(e => e.Key);

        Assert.Empty(empty);
    }

    private static Dictionary<string, string> ReadEntries(string fileName) =>
        XDocument.Load(Path.Combine(StringsDirectory, fileName))
            .Root!
            .Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? string.Empty);

    // Katalog z USOS_mobile.slnx, szukany w górę od katalogu wyjściowego testów.
    private static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "USOS_mobile.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Nie znaleziono katalogu repozytorium (USOS_mobile.slnx).");
    }
}
