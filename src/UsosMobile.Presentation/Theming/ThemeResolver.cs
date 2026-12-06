using UsosMobile.Core.Settings;

namespace UsosMobile.Presentation.Theming;

/// <summary>
/// Rozstrzyga, który schemat kolorów pokazać. Czysta logika bez MAUI – testowana w xUnit;
/// <c>MauiThemeService</c> podaje tylko motyw systemu i stosuje wynik.
/// </summary>
public static class ThemeResolver
{
    /// <summary>Czy użyć wariantu ciemnego.</summary>
    /// <param name="mode">Tryb wybrany przez użytkownika.</param>
    /// <param name="systemIsDark">Czy system telefonu ma włączony ciemny motyw.</param>
    public static bool UseDark(ThemeMode mode, bool systemIsDark) => mode switch
    {
        ThemeMode.Light => false,
        ThemeMode.Dark => true,
        _ => systemIsDark,
    };

    /// <summary>Schemat dla trybu, presetu i motywu systemu; nieznany preset → domyślny.</summary>
    /// <param name="mode">Tryb wybrany przez użytkownika.</param>
    /// <param name="presetId">Id presetu z ustawień (może być <see langword="null"/>).</param>
    /// <param name="systemIsDark">Czy system telefonu ma włączony ciemny motyw.</param>
    public static ColorScheme Resolve(ThemeMode mode, string? presetId, bool systemIsDark)
    {
        var preset = ColorPresets.Find(presetId);
        return UseDark(mode, systemIsDark) ? preset.Dark : preset.Light;
    }
}
