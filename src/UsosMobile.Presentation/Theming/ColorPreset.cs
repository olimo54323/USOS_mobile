namespace UsosMobile.Presentation.Theming;

/// <summary>
/// Preset kolorów wybierany przez użytkownika: wariant jasny i ciemny.
/// </summary>
/// <param name="Id">Stały identyfikator zapisywany w ustawieniach (np. <c>blue</c>); nie zmieniać.</param>
/// <param name="NameKey">Klucz nazwy w <c>Strings.resx</c>.</param>
/// <param name="Light">Schemat jasny.</param>
/// <param name="Dark">Schemat ciemny.</param>
public sealed record ColorPreset(string Id, string NameKey, ColorScheme Light, ColorScheme Dark);
