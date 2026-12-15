using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using UsosMobile.Api.OAuth;

namespace UsosMobile.Api.Client;

/// <summary>
/// Wywołuje metody USOS API: podpisane zapytanie POST, odczyt JSON, błędy jako <see cref="UsosApiException"/>.
/// </summary>
/// <remarks>
/// <para>
/// Zapytanie idzie na <c>{adres uczelni}services/{metoda}</c>, parametry metody w ciele formularza, a podpis
/// OAuth w nagłówku <c>Authorization</c>. Sekrety służą tylko do policzenia podpisu i nie są wysyłane.
/// </para>
/// <para>
/// Klient jest rejestrowany przez <c>AddHttpClient</c> (krótko żyjący, z <c>HttpClient</c> z puli). Nie trzymaj go
/// w polu obiektu-singletonu przez cały czas życia aplikacji – pobieraj z kontenera lub przez fabrykę.
/// </para>
/// </remarks>
public sealed class UsosClient
{
    private readonly HttpClient _http;
    private readonly OAuthSigner _signer;
    private readonly UsosRequestLimiter _limiter;

    /// <summary>Tworzy klienta.</summary>
    /// <param name="http">Klient HTTP (z <c>IHttpClientFactory</c>; limit czasu ustawiony przy rejestracji).</param>
    /// <param name="signer">Podpis OAuth 1.0a.</param>
    /// <param name="limiter">Wspólny limit równoczesnych zapytań.</param>
    public UsosClient(HttpClient http, OAuthSigner signer, UsosRequestLimiter limiter)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(signer);
        ArgumentNullException.ThrowIfNull(limiter);

        _http = http;
        _signer = signer;
        _limiter = limiter;
    }

    /// <summary>Wywołuje metodę USOS i odczytuje odpowiedź JSON.</summary>
    /// <typeparam name="T">Typ odpowiedzi.</typeparam>
    /// <param name="baseUrl">Adres instancji USOS API uczelni, np. <c>https://usosapi.polsl.pl/</c>; tylko HTTPS.</param>
    /// <param name="method">Metoda USOS bez prefiksu <c>services/</c>, np. <c>users/user</c>.</param>
    /// <param name="arguments">Parametry metody (niezakodowane), np. <c>fields</c>.</param>
    /// <param name="credentials">Klucz konsumenta i token użytkownika (bez tokenu dla metod publicznych).</param>
    /// <param name="responseType">Opis typu z kontekstu JSON generowanego przy kompilacji.</param>
    /// <param name="cancellationToken">Anulowanie przez wywołującego – kończy się <see cref="OperationCanceledException"/>.</param>
    /// <exception cref="UsosApiException">Błąd HTTP, sieci lub nieczytelna odpowiedź.</exception>
    public async Task<T> CallAsync<T>(
        Uri baseUrl,
        string method,
        IEnumerable<KeyValuePair<string, string>> arguments,
        OAuthCredentials credentials,
        JsonTypeInfo<T> responseType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(responseType);

        var body = await SendFormAsync(baseUrl, method, arguments, credentials, null, cancellationToken)
            .ConfigureAwait(false);
        return Deserialize(body, method, responseType);
    }

    /// <summary>
    /// Wywołuje metodę USOS, która zwraca surową treść zamiast JSON (np. plik z <c>blobbox/get</c>, XML UPO),
    /// i oddaje bajty z typem MIME i nazwą pliku z nagłówków. Błędy HTTP jak w <see cref="CallAsync"/>.
    /// </summary>
    /// <param name="baseUrl">Adres instancji USOS API uczelni; tylko HTTPS.</param>
    /// <param name="method">Metoda USOS bez prefiksu <c>services/</c>.</param>
    /// <param name="arguments">Parametry metody (niezakodowane).</param>
    /// <param name="credentials">Klucz konsumenta i opcjonalnie token użytkownika.</param>
    /// <param name="cancellationToken">Anulowanie przez wywołującego.</param>
    /// <exception cref="UsosApiException">Błąd HTTP albo sieci.</exception>
    public Task<UsosRawResponse> CallRawAsync(
        Uri baseUrl,
        string method,
        IEnumerable<KeyValuePair<string, string>> arguments,
        OAuthCredentials credentials,
        CancellationToken cancellationToken = default) =>
        SendLimitedAsync<UsosRawResponse>(baseUrl, method, arguments, credentials, null, ReadRawAsync, cancellationToken);

    /// <summary>
    /// Wysyła podpisane zapytanie i zwraca treść odpowiedzi bez odczytu JSON (np. form-encoded z metod
    /// <c>oauth/*</c>). Ten sam wymóg HTTPS, limit zapytań i obsługa błędów co w <see cref="CallAsync"/>.
    /// </summary>
    /// <param name="extraOAuthParameters">Dodatkowe parametry protokołu, np. <c>oauth_callback</c>, <c>oauth_verifier</c>.</param>
    internal Task<string> SendFormAsync(
        Uri baseUrl,
        string method,
        IEnumerable<KeyValuePair<string, string>> arguments,
        OAuthCredentials credentials,
        IEnumerable<KeyValuePair<string, string>>? extraOAuthParameters,
        CancellationToken cancellationToken) =>
        SendLimitedAsync<string>(
            baseUrl,
            method,
            arguments,
            credentials,
            extraOAuthParameters,
            (content, token) => content.ReadAsStringAsync(token),
            cancellationToken);

    private async Task<TResult> SendLimitedAsync<TResult>(
        Uri baseUrl,
        string method,
        IEnumerable<KeyValuePair<string, string>> arguments,
        OAuthCredentials credentials,
        IEnumerable<KeyValuePair<string, string>>? extraOAuthParameters,
        Func<HttpContent, CancellationToken, Task<TResult>> readContent,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(baseUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(credentials);

        // Token i podpis po zwykłym HTTP mógłby przechwycić każdy w tej samej sieci.
        if (baseUrl.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("Adres USOS API musi używać HTTPS.", nameof(baseUrl));
        }

        var url = new Uri(baseUrl, "services/" + method.TrimStart('/'));
        var parameters = arguments.ToList();

        await _limiter.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await SendAsync(url, method, parameters, credentials, extraOAuthParameters, readContent, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _limiter.Release();
        }
    }

    private async Task<TResult> SendAsync<TResult>(
        Uri url,
        string method,
        List<KeyValuePair<string, string>> parameters,
        OAuthCredentials credentials,
        IEnumerable<KeyValuePair<string, string>>? extraOAuthParameters,
        Func<HttpContent, CancellationToken, Task<TResult>> readContent,
        CancellationToken cancellationToken)
    {
        // Podpis liczony z tych samych (niezakodowanych) parametrów, które idą w ciele formularza.
        var oauth = _signer.CreateOAuthParameters("POST", url, parameters, credentials, extraOAuthParameters);

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(parameters),
        };
        request.Headers.TryAddWithoutValidation("Authorization", OAuthSigner.ToAuthorizationHeader(oauth));

        try
        {
            using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var status = response.StatusCode;
            if ((int)status is < 200 or > 299)
            {
                // Treść błędu zawsze jako tekst (JSON z opisem USOS), także dla metod zwracających pliki.
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                throw CreateHttpError(method, status, body);
            }

            return await readContent(response.Content, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Anulowanie, którego nie zlecił wywołujący, to limit czasu HttpClient.
            throw new UsosApiException(UsosErrorKind.Network, method, usosMessage: "Przekroczony czas odpowiedzi.", innerException: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new UsosApiException(UsosErrorKind.Network, method, usosMessage: "Brak połączenia z serwerem USOS.", innerException: ex);
        }
    }

    private static async Task<UsosRawResponse> ReadRawAsync(HttpContent content, CancellationToken cancellationToken)
    {
        var bytes = await content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        var disposition = content.Headers.ContentDisposition;
        var fileName = (disposition?.FileNameStar ?? disposition?.FileName)?.Trim('"', ' ');
        return new UsosRawResponse(
            bytes,
            content.Headers.ContentType?.MediaType,
            string.IsNullOrWhiteSpace(fileName) ? null : fileName);
    }

    private static T Deserialize<T>(string body, string method, JsonTypeInfo<T> responseType)
    {
        try
        {
            return JsonSerializer.Deserialize(body, responseType)
                ?? throw new UsosApiException(UsosErrorKind.InvalidResponse, method, usosMessage: "Pusta odpowiedź (null).");
        }
        catch (JsonException ex)
        {
            throw new UsosApiException(UsosErrorKind.InvalidResponse, method, usosMessage: "Niepoprawny JSON w odpowiedzi.", innerException: ex);
        }
    }

    private static UsosApiException CreateHttpError(string method, HttpStatusCode status, string body)
    {
        var kind = (int)status switch
        {
            401 => UsosErrorKind.Unauthorized,
            403 => UsosErrorKind.Forbidden,
            429 => UsosErrorKind.RateLimited,
            >= 500 => UsosErrorKind.Server,
            >= 400 => UsosErrorKind.BadRequest,
            _ => UsosErrorKind.InvalidResponse,
        };

        var error = TryReadError(body);
        return new UsosApiException(kind, method, status, error?.Message, error?.Error);
    }

    // Treść błędu bywa HTML-em (np. z serwera pośredniczącego) – wtedy zostaje sam kod HTTP.
    private static UsosErrorResponse? TryReadError(string body)
    {
        if (!body.TrimStart().StartsWith('{'))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(body, UsosJsonContext.Default.UsosErrorResponse);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
