namespace UsosMobile.Core.Settings;

/// <summary>
/// Tryb jasności motywu wybrany przez użytkownika.
/// </summary>
/// <remarks>
/// Wartość jest zapisywana w magazynie ustawień jako nazwa (np. <c>"Dark"</c>), nie liczba,
/// więc kolejność elementów można zmieniać bez psucia zapisanych ustawień.
/// </remarks>
public enum ThemeMode
{
    /// <summary>Jak w systemie telefonu (domyślnie).</summary>
    System,

    /// <summary>Zawsze jasny.</summary>
    Light,

    /// <summary>Zawsze ciemny.</summary>
    Dark,
}
