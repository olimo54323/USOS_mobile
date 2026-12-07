using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Authentication;
using UsosMobile.Presentation.Auth;

namespace UsosMobile.App.Services;

// Przeglądarka do logowania: WebAuthenticator otwiera stronę zgody w karcie nad aplikacją (Custom Tabs)
// i czeka na powrót przez adres zarejestrowany w WebAuthenticationCallbackActivity.
public sealed class MauiExternalBrowser : IExternalBrowser
{
	private readonly IWebAuthenticator _webAuthenticator;
	private readonly IBrowser _browser;

	public MauiExternalBrowser(IWebAuthenticator webAuthenticator, IBrowser browser)
	{
		ArgumentNullException.ThrowIfNull(webAuthenticator);
		ArgumentNullException.ThrowIfNull(browser);
		_webAuthenticator = webAuthenticator;
		_browser = browser;
	}

	public async Task<IReadOnlyDictionary<string, string>?> AuthenticateAsync(Uri url, Uri callbackUrl, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		try
		{
			var result = await _webAuthenticator.AuthenticateAsync(new WebAuthenticatorOptions
			{
				Url = url,
				CallbackUrl = callbackUrl,
			});

			// Properties: parametry z adresu powrotu (oauth_token, oauth_verifier).
			return result.Properties;
		}
		catch (TaskCanceledException)
		{
			// Użytkownik zamknął kartę przeglądarki – to nie błąd.
			return null;
		}
	}

	public async Task OpenAsync(Uri url, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		await _browser.OpenAsync(url, BrowserLaunchMode.SystemPreferred);
	}
}
