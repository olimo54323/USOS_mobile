using System.Globalization;
using UsosMobile.Core.Settings;

namespace UsosMobile.Presentation.Localization;

/// <summary>
/// Zamienia ustawienie języka na kulturę aplikacji. Obsługiwane: polski i angielski;
/// przy ustawieniu „Systemowy” każdy język telefonu inny niż polski daje angielski.
/// </summary>
public static class LanguageResolver
{
    /// <summary>Kultura polska (teksty i formaty dat/liczb).</summary>
    public static CultureInfo Polish { get; } = CultureInfo.GetCultureInfo("pl-PL");

    /// <summary>
    /// Kultura angielska. <c>en-GB</c>, nie <c>en-US</c>: format daty dzień/miesiąc jak w Polsce.
    /// </summary>
    public static CultureInfo English { get; } = CultureInfo.GetCultureInfo("en-GB");

    /// <summary>Kultura dla ustawienia i języka systemu.</summary>
    /// <param name="language">Ustawienie użytkownika.</param>
    /// <param name="systemCulture">Język telefonu (odczytany przy starcie, zanim aplikacja go zmieni).</param>
    public static CultureInfo Resolve(AppLanguage language, CultureInfo systemCulture)
    {
        ArgumentNullException.ThrowIfNull(systemCulture);

        return language switch
        {
            AppLanguage.Polish => Polish,
            AppLanguage.English => English,
            // Telefon po polsku → polski; każdy inny język → angielski (zrozumiały dla większości osób).
            _ => systemCulture.TwoLetterISOLanguageName == "pl" ? Polish : English,
        };
    }
}
