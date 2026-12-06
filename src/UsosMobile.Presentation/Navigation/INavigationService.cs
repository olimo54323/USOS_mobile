namespace UsosMobile.Presentation.Navigation;

/// <summary>
/// Nawigacja między ekranami po trasach. ViewModele nie znają MAUI <c>Shell</c>, więc da się je testować.
/// </summary>
public interface INavigationService
{
    /// <summary>Przechodzi do ekranu o podanej trasie (np. <c>settings</c>).</summary>
    /// <param name="route">Trasa zarejestrowana przez moduł.</param>
    Task GoToAsync(string route);
}
