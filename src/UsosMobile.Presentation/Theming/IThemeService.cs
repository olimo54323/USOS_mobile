using UsosMobile.Core.Settings;

namespace UsosMobile.Presentation.Theming;

/// <summary>
/// Stosuje motyw w aplikacji (implementacja w MAUI). Zmiana działa natychmiast, bez restartu.
/// </summary>
public interface IThemeService
{
    /// <summary>Ustawia tryb jasności i preset kolorów.</summary>
    /// <param name="mode">Tryb: systemowy, jasny albo ciemny.</param>
    /// <param name="presetId">Id presetu; nieznany lub <see langword="null"/> → preset domyślny.</param>
    void Apply(ThemeMode mode, string? presetId);
}
