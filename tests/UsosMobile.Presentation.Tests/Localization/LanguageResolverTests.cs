using System.Globalization;
using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Localization;

namespace UsosMobile.Presentation.Tests.Localization;

public class LanguageResolverTests
{
    [Theory]
    [InlineData(AppLanguage.Polish, "en-US", "pl-PL")]
    [InlineData(AppLanguage.English, "pl-PL", "en-GB")]
    [InlineData(AppLanguage.System, "pl-PL", "pl-PL")]
    [InlineData(AppLanguage.System, "en-GB", "en-GB")]
    [InlineData(AppLanguage.System, "en-US", "en-GB")]
    [InlineData(AppLanguage.System, "de-DE", "en-GB")]
    [InlineData(AppLanguage.System, "uk-UA", "en-GB")]
    public void Resolve_ReturnsPolishOrEnglish(AppLanguage language, string systemCulture, string expected)
    {
        var culture = LanguageResolver.Resolve(language, CultureInfo.GetCultureInfo(systemCulture));

        Assert.Equal(expected, culture.Name);
    }
}
