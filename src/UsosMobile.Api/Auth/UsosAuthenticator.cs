using UsosMobile.Api.Client;
using UsosMobile.Api.Configuration;
using UsosMobile.Api.OAuth;
using UsosMobile.Core.Auth;

namespace UsosMobile.Api.Auth;

/// <summary>
/// Logowanie OAuth 1.0a do USOS: <c>services/oauth/request_token</c>, strona zgody
/// <c>services/oauth/authorize</c> i <c>services/oauth/access_token</c>.
/// </summary>
/// <remarks>
/// <para>Odpowiedzi metod <c>oauth/*</c> są w formacie formularza (<c>oauth_token=…&amp;oauth_token_secret=…</c>),
/// nie JSON. Zapytania idą przez <see cref="UsosClient"/> – ten sam podpis, HTTPS, limit i obsługa błędów.</para>
/// <para>Singleton: <see cref="UsosClient"/> tworzy na każde wywołanie z <see cref="IHttpClientFactory"/>, żeby nie
/// trzymać jednego <c>HttpClient</c> przez cały czas życia aplikacji.</para>
/// </remarks>
public sealed class UsosAuthenticator : IUsosAuthorizationFlow
{
    /// <summary>
    /// Uprawnienia, o które prosimy przy logowaniu (widoczne dla użytkownika na stronie zgody):
    /// studia, oceny, dostęp bez wygasania po 2 h, e-mail i zdjęcie.
    /// </summary>
    public const string Scopes = "studies|grades|offline_access|email|photo";

    private const string RequestTokenMethod = "oauth/request_token";
    private const string AccessTokenMethod = "oauth/access_token";
    private const string OutOfBand = "oob";

    private readonly UsosConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly OAuthSigner _signer;
    private readonly UsosRequestLimiter _limiter;

    /// <summary>Tworzy obiekt logowania.</summary>
    /// <param name="configuration">Konfiguracja USOS (uczelnie i klucze konsumenta).</param>
    /// <param name="httpClientFactory">Fabryka klientów HTTP.</param>
    /// <param name="signer">Podpis OAuth 1.0a.</param>
    /// <param name="limiter">Wspólny limit zapytań.</param>
    public UsosAuthenticator(
        UsosConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        OAuthSigner signer,
        UsosRequestLimiter limiter)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(signer);
        ArgumentNullException.ThrowIfNull(limiter);

        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _signer = signer;
        _limiter = limiter;
    }

    /// <inheritdoc />
    public async Task<AuthorizationRequest> StartAsync(
        string universityId,
        Uri? callbackUrl,
        CancellationToken cancellationToken = default)
    {
        var university = FindUniversity(universityId);

        // Zapytanie podpisane samym kluczem konsumenta (bez tokenu); oauth_callback jest parametrem protokołu.
        var body = await CreateClient().SendFormAsync(
            university.BaseUrl,
            RequestTokenMethod,
            [new("scopes", Scopes)],
            new OAuthCredentials(university.ConsumerKey, university.ConsumerSecret),
            [new("oauth_callback", callbackUrl?.AbsoluteUri ?? OutOfBand)],
            cancellationToken).ConfigureAwait(false);

        var values = ParseForm(body);
        var token = Required(values, "oauth_token", RequestTokenMethod);
        var secret = Required(values, "oauth_token_secret", RequestTokenMethod);

        var authorizeUrl = new Uri(
            university.BaseUrl,
            "services/oauth/authorize?oauth_token=" + PercentEncoding.Encode(token));

        return new AuthorizationRequest(university.Id, token, secret, authorizeUrl);
    }

    /// <inheritdoc />
    public async Task<AccessToken> CompleteAsync(
        AuthorizationRequest request,
        string verifier,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(verifier);

        var university = FindUniversity(request.UniversityId);

        // Wymiana podpisana kluczem konsumenta i tymczasowym tokenem (z jego sekretem).
        var body = await CreateClient().SendFormAsync(
            university.BaseUrl,
            AccessTokenMethod,
            [],
            new OAuthCredentials(
                university.ConsumerKey,
                university.ConsumerSecret,
                request.RequestToken,
                request.RequestTokenSecret),
            [new("oauth_verifier", verifier)],
            cancellationToken).ConfigureAwait(false);

        var values = ParseForm(body);
        return new AccessToken(
            Required(values, "oauth_token", AccessTokenMethod),
            Required(values, "oauth_token_secret", AccessTokenMethod));
    }

    private UsosClient CreateClient() =>
        new(_httpClientFactory.CreateClient(UsosApiServiceCollectionExtensions.HttpClientName), _signer, _limiter);

    // Celowo bez UsosOptions.Find: ta wraca do uczelni domyślnej, a logowanie na inną uczelnię niż wybrana
    // byłoby mylące.
    private UsosUniversity FindUniversity(string universityId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(universityId);

        if (!_configuration.IsValid)
        {
            throw new InvalidOperationException(
                "Brak poprawnej konfiguracji USOS (klucza konsumenta) – logowanie jest niemożliwe.");
        }

        return _configuration.Options.Universities.FirstOrDefault(
                   u => string.Equals(u.Id, universityId, StringComparison.OrdinalIgnoreCase))
               ?? throw new ArgumentException($"Nieznana uczelnia: {universityId}.", nameof(universityId));
    }

    private static Dictionary<string, string> ParseForm(string body)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in body.Trim().Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            if (separator > 0)
            {
                values[PercentEncoding.DecodeForm(pair[..separator])] = PercentEncoding.DecodeForm(pair[(separator + 1)..]);
            }
        }

        return values;
    }

    private static string Required(Dictionary<string, string> values, string name, string method) =>
        values.TryGetValue(name, out var value) && !string.IsNullOrEmpty(value)
            ? value
            : throw new UsosApiException(UsosErrorKind.InvalidResponse, method, usosMessage: $"Brak pola {name} w odpowiedzi.");
}
