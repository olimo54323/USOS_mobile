namespace UsosMobile.Presentation.Navigation;

/// <summary>
/// Nawigacja między ekranami po trasach. ViewModele nie znają MAUI <c>Shell</c>, więc da się je testować.
/// </summary>
public interface INavigationService
{
    /// <summary>Przechodzi do ekranu o podanej trasie (np. <c>settings</c>).</summary>
    /// <param name="route">Trasa zarejestrowana przez moduł.</param>
    Task GoToAsync(string route);

    /// <summary>Pyta użytkownika o potwierdzenie (okno z dwoma przyciskami).</summary>
    /// <param name="title">Tytuł okna.</param>
    /// <param name="message">Treść pytania.</param>
    /// <param name="accept">Tekst przycisku potwierdzenia.</param>
    /// <param name="cancel">Tekst przycisku rezygnacji.</param>
    /// <returns><see langword="true"/>, gdy użytkownik potwierdził.</returns>
    Task<bool> ConfirmAsync(string title, string message, string accept, string cancel);
}
