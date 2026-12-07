using UsosMobile.Core.Auth;

namespace UsosMobile.Presentation.Auth;

/// <summary>
/// Logowanie od strony UI: łączy <see cref="AuthService"/> z przeglądarką. Dwa tryby: z adresem powrotu
/// (aplikacja sama odbiera verifier) i PIN (użytkownik przepisuje kod ze strony USOS).
/// </summary>
public sealed class SignInCoordinator
{
    private readonly AuthService _auth;
    private readonly IExternalBrowser _browser;

    /// <summary>Tworzy koordynator.</summary>
    /// <param name="auth">Stan logowania.</param>
    /// <param name="browser">Przeglądarka.</param>
    public SignInCoordinator(AuthService auth, IExternalBrowser browser)
    {
        ArgumentNullException.ThrowIfNull(auth);
        ArgumentNullException.ThrowIfNull(browser);
        _auth = auth;
        _browser = browser;
    }

    /// <summary>
    /// Logowanie z adresem powrotu: request token → strona zgody w przeglądarce → verifier z adresu powrotu
    /// → access token. Błędy nie są rzucane, tylko zwracane w wyniku.
    /// </summary>
    /// <param name="universityId">Identyfikator uczelni.</param>
    /// <param name="cancellationToken">Anulowanie przez wywołującego (wtedy <see cref="OperationCanceledException"/>).</param>
    public async Task<SignInResult> SignInWithBrowserAsync(string universityId, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = await _auth.BeginSignInAsync(universityId, AuthCallback.Url, cancellationToken);
            var parameters = await _browser.AuthenticateAsync(request.AuthorizeUrl, AuthCallback.Url, cancellationToken);
            if (parameters is null)
            {
                return SignInResult.Cancelled();
            }

            // OAuth 1.0a: powrót niesie oauth_token i oauth_verifier. Token jest wymagany, bo tylko po nim
            // poznamy, że verifier dotyczy naszego logowania (AuthService porównuje go z request tokenem).
            if (!parameters.TryGetValue("oauth_verifier", out var verifier) || string.IsNullOrWhiteSpace(verifier)
                || !parameters.TryGetValue("oauth_token", out var returnedToken) || string.IsNullOrEmpty(returnedToken))
            {
                return SignInResult.Failed(new InvalidOperationException("Adres powrotu z USOS nie zawiera wymaganych parametrów."));
            }

            var session = await _auth.CompleteSignInAsync(request, verifier, returnedToken, cancellationToken);
            return SignInResult.Succeeded(session);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return SignInResult.Failed(ex);
        }
    }

    /// <summary>
    /// Tryb PIN, krok 1: request token bez adresu powrotu (<c>oob</c>) i strona zgody w przeglądarce.
    /// Błędy (sieć, USOS) są rzucane – ekran pokazuje komunikat i nie przechodzi do pola PIN.
    /// </summary>
    /// <param name="universityId">Identyfikator uczelni.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <returns>Rozpoczęte logowanie – przekaż je do <see cref="CompletePinSignInAsync"/>.</returns>
    public async Task<AuthorizationRequest> BeginPinSignInAsync(string universityId, CancellationToken cancellationToken = default)
    {
        var request = await _auth.BeginSignInAsync(universityId, callbackUrl: null, cancellationToken);
        await _browser.OpenAsync(request.AuthorizeUrl, cancellationToken);
        return request;
    }

    /// <summary>Tryb PIN, krok 2: wymiana PIN-u na access token. Błędy są zwracane w wyniku.</summary>
    /// <param name="request">Wynik <see cref="BeginPinSignInAsync"/>.</param>
    /// <param name="pin">PIN przepisany przez użytkownika.</param>
    /// <param name="cancellationToken">Anulowanie przez wywołującego (wtedy <see cref="OperationCanceledException"/>).</param>
    public async Task<SignInResult> CompletePinSignInAsync(
        AuthorizationRequest request,
        string pin,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var session = await _auth.CompleteSignInAsync(request, pin, returnedToken: null, cancellationToken);
            return SignInResult.Succeeded(session);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return SignInResult.Failed(ex);
        }
    }
}
