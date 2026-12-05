namespace UsosMobile.Core.Settings;

/// <summary>
/// Język interfejsu wybrany przez użytkownika. Decyduje też o wersji językowej treści z USOS.
/// </summary>
/// <remarks>
/// Wartość jest zapisywana w magazynie ustawień jako nazwa (np. <c>"English"</c>), nie liczba.
/// </remarks>
public enum AppLanguage
{
    /// <summary>Jak w systemie telefonu (domyślnie).</summary>
    System,

    /// <summary>Polski.</summary>
    Polish,

    /// <summary>Angielski.</summary>
    English,
}
