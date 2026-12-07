namespace UsosMobile.Presentation.Auth;

/// <summary>Przeglądarka do logowania na stronie USOS (w aplikacji: MAUI <c>Browser</c> i <see cref="BrowserAuthSession"/>).</summary>
public interface IExternalBrowser
{
    /// <summary>
    /// Otwiera stronę zgody i czeka na powrót do aplikacji przez <paramref name="callbackUrl"/>.
    /// </summary>
    /// <param name="url">Adres strony zgody USOS.</param>
    /// <param name="callbackUrl">Adres powrotu zarejestrowany przez aplikację.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <returns>Parametry z adresu powrotu albo <see langword="null"/>, gdy użytkownik zamknął przeglądarkę.</returns>
    Task<IReadOnlyDictionary<string, string>?> AuthenticateAsync(Uri url, Uri callbackUrl, CancellationToken cancellationToken);

    /// <summary>Otwiera stronę w przeglądarce bez czekania na powrót (tryb PIN).</summary>
    /// <param name="url">Adres strony.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task OpenAsync(Uri url, CancellationToken cancellationToken);
}
