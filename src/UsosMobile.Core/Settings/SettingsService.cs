using UsosMobile.Core.Abstractions;

namespace UsosMobile.Core.Settings;

/// <summary>
/// Odczytuje i zapisuje <see cref="AppSettings"/> w magazynie <see cref="ISettingsStore"/>.
/// </summary>
/// <remarks>
/// Odczyt nigdy nie rzuca wyjątku z powodu zawartości magazynu: brak wartości albo wartość
/// nieprawidłowa (np. zapisana przez inną wersję aplikacji) daje wartość domyślną.
/// </remarks>
public sealed class SettingsService
{
    private readonly ISettingsStore _store;

    /// <summary>Tworzy usługę działającą na podanym magazynie.</summary>
    /// <param name="store">Magazyn ustawień.</param>
    public SettingsService(ISettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <summary>Wczytuje ustawienia; brakujące lub nieprawidłowe wartości zastępuje domyślnymi.</summary>
    public AppSettings Load()
    {
        var defaults = new AppSettings();

        return new AppSettings
        {
            Theme = ReadEnum(SettingsKeys.Theme, defaults.Theme),
            Language = ReadEnum(SettingsKeys.Language, defaults.Language),
            ColorPresetId = ReadOptionalText(SettingsKeys.ColorPreset),
        };
    }

    /// <summary>Zapisuje wszystkie ustawienia. Inne klucze w magazynie pozostają bez zmian.</summary>
    /// <param name="settings">Ustawienia do zapisania.</param>
    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        // Zapis nazwy, nie liczby: zmiana kolejności w enumie nie zmieni znaczenia zapisanych danych.
        _store.SetString(SettingsKeys.Theme, settings.Theme.ToString());
        _store.SetString(SettingsKeys.Language, settings.Language.ToString());
        // Magazyn nie ma usuwania klucza, więc brak wartości zapisujemy jako pusty tekst.
        _store.SetString(SettingsKeys.ColorPreset, settings.ColorPresetId ?? string.Empty);
    }

    // Pusty tekst lub same spacje traktujemy jak brak wartości.
    private string? ReadOptionalText(string key)
    {
        var raw = _store.GetString(key);
        return string.IsNullOrWhiteSpace(raw) ? null : raw;
    }

    private TEnum ReadEnum<TEnum>(string key, TEnum fallback)
        where TEnum : struct, Enum
    {
        var raw = _store.GetString(key);

        // Enum.TryParse przyjmuje też tekst liczbowy (np. "5") i zwraca wtedy wartość spoza enuma,
        // dlatego dodatkowo sprawdzamy Enum.IsDefined. Wielkość liter musi się zgadzać,
        // bo zapisujemy dokładnie wynik ToString().
        return Enum.TryParse(raw, ignoreCase: false, out TEnum value) && Enum.IsDefined(value)
            ? value
            : fallback;
    }
}
