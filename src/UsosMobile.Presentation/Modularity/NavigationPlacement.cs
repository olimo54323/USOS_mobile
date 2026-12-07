namespace UsosMobile.Presentation.Modularity;

/// <summary>
/// Miejsce, w którym pozycja nawigacji pojawia się w powłoce aplikacji.
/// </summary>
public enum NavigationPlacement
{
    /// <summary>Zakładka na dolnym pasku.</summary>
    Tab,

    /// <summary>Pozycja na liście w zakładce „Więcej”.</summary>
    More,

    /// <summary>
    /// Sama trasa, bez pozycji na pasku i na liście – ekran otwierany z kodu (np. logowanie z bloku konta w „Więcej”).
    /// </summary>
    RouteOnly,
}
