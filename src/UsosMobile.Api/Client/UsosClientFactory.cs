using UsosMobile.Api.OAuth;

namespace UsosMobile.Api.Client;

/// <summary>
/// Tworzy krótko żyjące <see cref="UsosClient"/> dla usług-singletonów (logowanie, dane z USOS):
/// <c>HttpClient</c> z <see cref="IHttpClientFactory"/>, wspólny podpis i limit zapytań.
/// </summary>
internal sealed class UsosClientFactory
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly OAuthSigner _signer;
    private readonly UsosRequestLimiter _limiter;

    public UsosClientFactory(IHttpClientFactory httpClientFactory, OAuthSigner signer, UsosRequestLimiter limiter)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(signer);
        ArgumentNullException.ThrowIfNull(limiter);

        _httpClientFactory = httpClientFactory;
        _signer = signer;
        _limiter = limiter;
    }

    /// <summary>Nowy klient na jedno wywołanie (nie trzymaj go w polu).</summary>
    public UsosClient Create() =>
        new(_httpClientFactory.CreateClient(UsosApiServiceCollectionExtensions.HttpClientName), _signer, _limiter);
}
