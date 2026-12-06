using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Theming;

namespace UsosMobile.Presentation.Settings;

/// <summary>
/// Ekran ustawień: tryb motywu, preset kolorów i język. Wybór działa od razu i jest zapisywany.
/// </summary>
/// <remarks>
/// Rejestrowany jako singleton: nasłuchuje zmiany języka przez cały czas życia aplikacji,
/// więc nie zostawia subskrypcji przy każdym wejściu w ekran.
/// </remarks>
public sealed class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly IThemeService _theme;
    private readonly ILocalizationService _localization;
    private AppSettings _current;

    /// <summary>Tworzy ViewModel ze stanem z zapisanych ustawień.</summary>
    public SettingsViewModel(SettingsService settings, IThemeService theme, ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(localization);

        _settings = settings;
        _theme = theme;
        _localization = localization;
        _current = settings.Load();

        ThemeOptions =
        [
            Option("Theme_System", () => SelectTheme(ThemeMode.System)),
            Option("Theme_Light", () => SelectTheme(ThemeMode.Light)),
            Option("Theme_Dark", () => SelectTheme(ThemeMode.Dark)),
        ];

        PresetOptions = ColorPresets.All
            .Select(preset => Option(preset.NameKey, () => SelectPreset(preset.Id)))
            .ToList();

        // Nazwy języków są takie same w obu plikach .resx („Polski”, „English”): osoba, która przypadkiem
        // przełączy się na nieznany język, nadal znajdzie swój.
        LanguageOptions =
        [
            Option("Language_System", () => SelectLanguage(AppLanguage.System)),
            Option("Language_Polish", () => SelectLanguage(AppLanguage.Polish)),
            Option("Language_English", () => SelectLanguage(AppLanguage.English)),
        ];

        // Stan początkowy bez uruchamiania akcji wyboru (nic nie zapisujemy ani nie stosujemy przy otwarciu).
        ThemeOptions[(int)_current.Theme].SetSelectedSilently(true);
        LanguageOptions[(int)_current.Language].SetSelectedSilently(true);
        var presetIndex = ColorPresets.All.ToList().IndexOf(ColorPresets.Find(_current.ColorPresetId));
        PresetOptions[presetIndex].SetSelectedSilently(true);

        _localization.PropertyChanged += OnLanguageChanged;
    }

    /// <summary>Tryby motywu: systemowy, jasny, ciemny (kolejność jak w <see cref="ThemeMode"/>).</summary>
    public IReadOnlyList<SelectableOption> ThemeOptions { get; }

    /// <summary>Presety kolorów w kolejności z <see cref="ColorPresets.All"/>.</summary>
    public IReadOnlyList<SelectableOption> PresetOptions { get; }

    /// <summary>Języki: systemowy, polski, angielski (kolejność jak w <see cref="AppLanguage"/>).</summary>
    public IReadOnlyList<SelectableOption> LanguageOptions { get; }

    private SelectableOption Option(string titleKey, Action onSelected) =>
        new(titleKey, _localization[titleKey], onSelected);

    private void SelectTheme(ThemeMode mode)
    {
        Deselect(ThemeOptions, (int)mode);
        Save(_current with { Theme = mode });
        _theme.Apply(_current.Theme, _current.ColorPresetId);
    }

    private void SelectPreset(string presetId)
    {
        Deselect(PresetOptions, ColorPresets.All.ToList().FindIndex(p => p.Id == presetId));
        Save(_current with { ColorPresetId = presetId });
        _theme.Apply(_current.Theme, _current.ColorPresetId);
    }

    private void SelectLanguage(AppLanguage language)
    {
        Deselect(LanguageOptions, (int)language);
        Save(_current with { Language = language });
        _localization.SetLanguage(language);
    }

    private void Save(AppSettings settings)
    {
        _current = settings;
        _settings.Save(settings);
    }

    // Odznacza pozostałe opcje grupy, żeby stan ViewModelu zgadzał się z widokiem.
    private static void Deselect(IReadOnlyList<SelectableOption> options, int selectedIndex)
    {
        for (var i = 0; i < options.Count; i++)
        {
            if (i != selectedIndex)
            {
                options[i].SetSelectedSilently(false);
            }
        }
    }

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        foreach (var option in ThemeOptions.Concat(PresetOptions).Concat(LanguageOptions))
        {
            option.Title = _localization[option.TitleKey];
        }
    }
}
