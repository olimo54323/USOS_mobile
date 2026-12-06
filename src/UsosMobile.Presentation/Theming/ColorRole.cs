namespace UsosMobile.Presentation.Theming;

/// <summary>
/// Rola koloru w motywie, wzorowana na Material 3. Nazwa roli jest kluczem zasobu w XAML
/// (np. <c>{DynamicResource Primary}</c>), więc zmiana nazwy wymaga zmiany stylów.
/// </summary>
/// <remarks>Pary <c>X</c>/<c>OnX</c>: <c>OnX</c> to kolor tekstu i ikon na tle <c>X</c>.</remarks>
public enum ColorRole
{
    /// <summary>Kolor główny: aktywna zakładka, przyciski główne.</summary>
    Primary,

    /// <summary>Tekst na <see cref="Primary"/>.</summary>
    OnPrimary,

    /// <summary>Wyróżnione tło o mniejszej sile niż <see cref="Primary"/>.</summary>
    PrimaryContainer,

    /// <summary>Tekst na <see cref="PrimaryContainer"/>.</summary>
    OnPrimaryContainer,

    /// <summary>Kolor drugorzędny.</summary>
    Secondary,

    /// <summary>Tekst na <see cref="Secondary"/>.</summary>
    OnSecondary,

    /// <summary>Tło stron.</summary>
    Surface,

    /// <summary>Tekst na <see cref="Surface"/>.</summary>
    OnSurface,

    /// <summary>Tło elementów odróżnionych od strony (np. pola, karty).</summary>
    SurfaceVariant,

    /// <summary>Tekst drugorzędny i ikony nieaktywne.</summary>
    OnSurfaceVariant,

    /// <summary>Tło pasków nawigacji (dolny pasek zakładek).</summary>
    SurfaceContainer,

    /// <summary>Obramowania i separatory.</summary>
    Outline,

    /// <summary>Błędy.</summary>
    Error,

    /// <summary>Tekst na <see cref="Error"/>.</summary>
    OnError,

    /// <summary>Blok zajęć: wykład.</summary>
    ClassLecture,

    /// <summary>Blok zajęć: laboratorium.</summary>
    ClassLab,

    /// <summary>Blok zajęć: ćwiczenia.</summary>
    ClassExercise,

    /// <summary>Blok zajęć: seminarium / projekt.</summary>
    ClassSeminar,

    /// <summary>Blok zajęć: inne typy i zajęcia własne.</summary>
    ClassOther,

    /// <summary>Tekst na każdym bloku zajęć (<c>Class*</c>).</summary>
    OnClass,
}
