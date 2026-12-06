using System.ComponentModel;
using System.Globalization;
using System.Resources;
using UsosMobile.Core.Settings;

namespace UsosMobile.Presentation.Localization;

/// <summary>
/// Implementacja <see cref="ILocalizationService"/> na <see cref="ResourceManager"/> (pliki <c>.resx</c>).
/// </summary>
/// <remarks>
/// Serwis nie zmienia sam globalnej kultury procesu (to utrudniałoby testy); robi to wywołanie zwrotne
/// <c>onCultureChanged</c> przekazane przez aplikację.
/// </remarks>
public sealed class LocalizationService : ILocalizationService
{
    private readonly ResourceManager _resources;
    private readonly CultureInfo _systemCulture;
    private readonly Action<CultureInfo>? _onCultureChanged;
    private CultureInfo _culture;

    /// <summary>Tworzy serwis; do czasu <see cref="SetLanguage"/> obowiązuje ustawienie „Systemowy”.</summary>
    /// <param name="resources">Zasoby tekstów (<c>Strings.resx</c> i jego tłumaczenia).</param>
    /// <param name="systemCulture">Język telefonu, odczytany przy starcie, zanim aplikacja zmieni kulturę.</param>
    /// <param name="onCultureChanged">Wywoływane przy każdej zmianie kultury (np. ustawienie kultury procesu).</param>
    public LocalizationService(ResourceManager resources, CultureInfo systemCulture, Action<CultureInfo>? onCultureChanged = null)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(systemCulture);

        _resources = resources;
        _systemCulture = systemCulture;
        _onCultureChanged = onCultureChanged;
        _culture = LanguageResolver.Resolve(AppLanguage.System, systemCulture);
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <inheritdoc />
    public string this[string key] => _resources.GetString(key, _culture) ?? key;

    /// <inheritdoc />
    public string CurrentLanguageCode => _culture.TwoLetterISOLanguageName;

    /// <inheritdoc />
    public void SetLanguage(AppLanguage language)
    {
        var culture = LanguageResolver.Resolve(language, _systemCulture);

        _onCultureChanged?.Invoke(culture);

        if (culture.Equals(_culture))
        {
            return;
        }

        _culture = culture;

        // Pusta nazwa właściwości = „zmieniło się wszystko”: odświeża bindingi do każdego klucza indeksatora.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}
