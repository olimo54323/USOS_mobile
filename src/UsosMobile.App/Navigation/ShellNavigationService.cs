using Microsoft.Maui.ApplicationModel;
using UsosMobile.Presentation.Navigation;

namespace UsosMobile.App.Navigation;

// Nawigacja przez MAUI Shell. Trasa względna (np. "settings") kładzie ekran na stos bieżącej zakładki,
// więc strzałka wstecz wraca do listy „Więcej”. Zawsze na wątku UI: zmiana logowania (np. 401) może
// przyjść z wątku w tle.
public sealed class ShellNavigationService : INavigationService
{
	public Task GoToAsync(string route) =>
		MainThread.InvokeOnMainThreadAsync(() => CurrentShell().GoToAsync(route));

	public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel) =>
		MainThread.InvokeOnMainThreadAsync(() => CurrentShell().DisplayAlertAsync(title, message, accept, cancel));

	private static Shell CurrentShell() =>
		Shell.Current ?? throw new InvalidOperationException("Brak Shell.Current.");
}
