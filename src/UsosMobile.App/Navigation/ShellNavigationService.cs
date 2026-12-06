using UsosMobile.Presentation.Navigation;

namespace UsosMobile.App.Navigation;

// Nawigacja przez MAUI Shell. Trasa względna (np. "settings") kładzie ekran na stos bieżącej zakładki,
// więc strzałka wstecz wraca do listy „Więcej”.
public sealed class ShellNavigationService : INavigationService
{
	public Task GoToAsync(string route) =>
		Shell.Current?.GoToAsync(route) ?? throw new InvalidOperationException("Brak Shell.Current.");
}
