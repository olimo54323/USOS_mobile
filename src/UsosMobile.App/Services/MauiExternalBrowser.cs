using Microsoft.Maui.ApplicationModel;
using UsosMobile.Presentation.Auth;

namespace UsosMobile.App.Services;

// Przeglądarka do logowania: strona zgody w karcie Chrome nad aplikacją (Browser, jak w trybie PIN).
// Powrót odbiera WebAuthenticationCallbackActivity i przekazuje go do BrowserAuthSession.
// Bez MAUI WebAuthenticator – na telefonie czekał bez końca i nie otwierał karty.
public sealed class MauiExternalBrowser : IExternalBrowser
{
	private readonly BrowserAuthSession _session;
	private readonly IBrowser _browser;

	public MauiExternalBrowser(BrowserAuthSession session, IBrowser browser)
	{
		ArgumentNullException.ThrowIfNull(session);
		ArgumentNullException.ThrowIfNull(browser);
		_session = session;
		_browser = browser;
	}

	public async Task<IReadOnlyDictionary<string, string>?> AuthenticateAsync(Uri url, Uri callbackUrl, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		// Najpierw oczekiwanie, potem karta – powrót nie może przyjść przed Begin.
		var result = _session.Begin(callbackUrl, cancellationToken);

		bool opened;
		try
		{
			opened = await _browser.OpenAsync(url, BrowserLaunchMode.SystemPreferred);
		}
		catch (Exception)
		{
			_session.Cancel();
			throw;
		}

		if (!opened)
		{
			_session.Cancel();
			throw new InvalidOperationException("Nie udało się otworzyć przeglądarki.");
		}

		// Parametry z adresu powrotu albo null, gdy użytkownik zamknął kartę i wrócił do aplikacji.
		return await result;
	}

	public async Task OpenAsync(Uri url, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		await _browser.OpenAsync(url, BrowserLaunchMode.SystemPreferred);
	}
}
