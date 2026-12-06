using System.ComponentModel;
using System.Globalization;
using System.Resources;
using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Localization;

namespace UsosMobile.Presentation.Tests.Localization;

// Testy na małych plikach TestStrings.resx (PL) i TestStrings.en.resx (EN) z tego projektu.
public class LocalizationServiceTests
{
    private static readonly ResourceManager TestResources =
        new("UsosMobile.Presentation.Tests.Localization.TestStrings", typeof(LocalizationServiceTests).Assembly);

    private static LocalizationService Create(string systemCulture, Action<CultureInfo>? onCultureChanged = null) =>
        new(TestResources, CultureInfo.GetCultureInfo(systemCulture), onCultureChanged);

    [Fact]
    public void Indexer_SystemPolish_ReturnsPolishText()
    {
        var service = Create("pl-PL");

        Assert.Equal("Cześć", service["Hello"]);
    }

    [Fact]
    public void Indexer_AfterSetLanguageEnglish_ReturnsEnglishText()
    {
        var service = Create("pl-PL");

        service.SetLanguage(AppLanguage.English);

        Assert.Equal("Hello", service["Hello"]);
    }

    [Fact]
    public void Indexer_MissingKey_ReturnsKey()
    {
        var service = Create("pl-PL");

        Assert.Equal("Brak_Klucza", service["Brak_Klucza"]);
    }

    [Fact]
    public void SetLanguage_Change_RaisesPropertyChangedForAllProperties()
    {
        var service = Create("pl-PL");
        var events = new List<PropertyChangedEventArgs>();
        service.PropertyChanged += (_, args) => events.Add(args);

        service.SetLanguage(AppLanguage.English);

        var raised = Assert.Single(events);
        Assert.True(string.IsNullOrEmpty(raised.PropertyName));
    }

    [Fact]
    public void SetLanguage_SameLanguage_DoesNotRaisePropertyChanged()
    {
        var service = Create("pl-PL");
        var raised = false;
        service.PropertyChanged += (_, _) => raised = true;

        service.SetLanguage(AppLanguage.Polish);

        Assert.False(raised);
    }

    // Wywołanie zwrotne ustawia kulturę procesu – także przy starcie, gdy język się nie zmienia.
    [Fact]
    public void SetLanguage_AlwaysInvokesCultureCallback()
    {
        var cultures = new List<string>();
        var service = Create("pl-PL", c => cultures.Add(c.Name));

        service.SetLanguage(AppLanguage.System);
        service.SetLanguage(AppLanguage.English);

        Assert.Equal(new[] { "pl-PL", "en-GB" }, cultures);
    }

    [Theory]
    [InlineData(AppLanguage.Polish, "pl")]
    [InlineData(AppLanguage.English, "en")]
    public void CurrentLanguageCode_MatchesLanguage(AppLanguage language, string expected)
    {
        var service = Create("de-DE");

        service.SetLanguage(language);

        Assert.Equal(expected, service.CurrentLanguageCode);
    }
}
