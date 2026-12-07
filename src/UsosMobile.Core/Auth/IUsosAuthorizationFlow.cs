namespace UsosMobile.Core.Auth;

/// <summary>
/// Kroki logowania OAuth 1.0a do USOS (implementacja w projekcie Api).
/// </summary>
/// <remarks>
/// <list type="number">
/// <item><see cref="StartAsync"/> – aplikacja prosi o request token i dostaje adres strony zgody.</item>
/// <item>Użytkownik loguje się w przeglądarce i zatwierdza dostęp; USOS oddaje verifier (callback lub PIN).</item>
/// <item><see cref="CompleteAsync"/> – aplikacja wymienia request token i verifier na access token.</item>
/// </list>
/// </remarks>
public interface IUsosAuthorizationFlow
{
    /// <summary>Pobiera request token i tworzy adres strony zgody.</summary>
    /// <param name="universityId">Identyfikator uczelni z konfiguracji USOS.</param>
    /// <param name="callbackUrl">Adres powrotu po zgodzie; <see langword="null"/> – tryb PIN (<c>oob</c>).</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<AuthorizationRequest> StartAsync(string universityId, Uri? callbackUrl, CancellationToken cancellationToken = default);

    /// <summary>Wymienia request token i verifier na access token.</summary>
    /// <param name="request">Wynik <see cref="StartAsync"/>.</param>
    /// <param name="verifier">Verifier z adresu powrotu albo PIN przepisany przez użytkownika.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<AccessToken> CompleteAsync(AuthorizationRequest request, string verifier, CancellationToken cancellationToken = default);
}
