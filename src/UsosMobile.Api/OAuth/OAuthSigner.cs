using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace UsosMobile.Api.OAuth;

/// <summary>
/// Podpis zapytań OAuth 1.0a metodą HMAC-SHA1 (RFC 5849 §3.4) i nagłówek <c>Authorization</c> (§3.5.1).
/// </summary>
/// <remarks>
/// <para>Jak powstaje podpis:</para>
/// <list type="number">
/// <item>Zbieramy wszystkie parametry: z adresu (query), z ciała formularza i parametry <c>oauth_*</c>
/// (bez samego <c>oauth_signature</c>).</item>
/// <item>Kodujemy nazwy i wartości (<see cref="PercentEncoding"/>), sortujemy po nazwie, a przy równych
/// nazwach po wartości, i łączymy w <c>a=1&amp;b=2</c>.</item>
/// <item>Baza podpisu: <c>METODA&amp;zakodowany_adres_bez_query&amp;zakodowane_parametry</c>.</item>
/// <item>Klucz HMAC: <c>sekret_konsumenta&amp;sekret_tokenu</c> (oba zakodowane; bez tokenu – pusty po <c>&amp;</c>).</item>
/// <item>Podpis to HMAC-SHA1 bazy, zapisany w Base64.</item>
/// </list>
/// <para>
/// Serwer liczy to samo po swojej stronie; zgodność podpisów dowodzi, że zapytanie wysłał ktoś, kto zna
/// sekrety, a sekrety nigdy nie są przesyłane. Znacznik czasu i jednorazowy <c>oauth_nonce</c> chronią
/// przed powtórzeniem przechwyconego zapytania.
/// </para>
/// </remarks>
public sealed class OAuthSigner
{
    private const string SignatureMethod = "HMAC-SHA1";

    private readonly TimeProvider _time;
    private readonly Func<string> _nonce;

    /// <summary>Tworzy obiekt podpisujący.</summary>
    /// <param name="time">Źródło czasu dla <c>oauth_timestamp</c>; domyślnie zegar systemowy.</param>
    /// <param name="nonceGenerator">Generator <c>oauth_nonce</c>; domyślnie 16 losowych bajtów w zapisie szesnastkowym.</param>
    public OAuthSigner(TimeProvider? time = null, Func<string>? nonceGenerator = null)
    {
        _time = time ?? TimeProvider.System;
        _nonce = nonceGenerator ?? NewNonce;
    }

    /// <summary>
    /// Tworzy komplet parametrów <c>oauth_*</c> razem z podpisem dla danego zapytania.
    /// </summary>
    /// <param name="method">Metoda HTTP, np. <c>POST</c>.</param>
    /// <param name="url">Adres zapytania; parametry z części query wchodzą do podpisu.</param>
    /// <param name="bodyParameters">Parametry ciała formularza w postaci niezakodowanej (puste dla GET).</param>
    /// <param name="credentials">Klucz konsumenta i opcjonalny token.</param>
    /// <param name="extraOAuthParameters">
    /// Dodatkowe parametry protokołu, np. <c>oauth_callback</c> (request token) lub <c>oauth_verifier</c> (access token).
    /// </param>
    /// <returns>Parametry <c>oauth_*</c> w kolejności alfabetycznej, z <c>oauth_signature</c> na końcu.</returns>
    public IReadOnlyList<KeyValuePair<string, string>> CreateOAuthParameters(
        string method,
        Uri url,
        IEnumerable<KeyValuePair<string, string>> bodyParameters,
        OAuthCredentials credentials,
        IEnumerable<KeyValuePair<string, string>>? extraOAuthParameters = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(bodyParameters);
        ArgumentNullException.ThrowIfNull(credentials);

        // oauth_version jest w RFC 5849 opcjonalne (§3.1), więc go nie wysyłamy.
        var oauth = new List<KeyValuePair<string, string>>
        {
            new("oauth_consumer_key", credentials.ConsumerKey),
            new("oauth_nonce", _nonce()),
            new("oauth_signature_method", SignatureMethod),
            new("oauth_timestamp", _time.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
        };

        if (credentials.Token is not null)
        {
            oauth.Add(new("oauth_token", credentials.Token));
        }

        if (extraOAuthParameters is not null)
        {
            oauth.AddRange(extraOAuthParameters);
        }

        oauth.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));

        var baseString = BuildSignatureBaseString(method, url, bodyParameters.Concat(oauth));
        var signature = ComputeSignature(baseString, credentials.ConsumerSecret, credentials.TokenSecret);

        oauth.Add(new("oauth_signature", signature));
        return oauth;
    }

    /// <summary>
    /// Baza podpisu (RFC 5849 §3.4.1): metoda, adres bez query i znormalizowane parametry.
    /// </summary>
    /// <param name="method">Metoda HTTP.</param>
    /// <param name="url">Adres zapytania; parametry query są dołączane do parametrów.</param>
    /// <param name="parameters">Parametry ciała i <c>oauth_*</c> (bez <c>oauth_signature</c>), niezakodowane.</param>
    public static string BuildSignatureBaseString(
        string method,
        Uri url,
        IEnumerable<KeyValuePair<string, string>> parameters)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(parameters);

        var all = ParseQuery(url).Concat(parameters);

        return string.Join(
            '&',
            method.ToUpperInvariant(),
            PercentEncoding.Encode(BaseUri(url)),
            PercentEncoding.Encode(NormalizeParameters(all)));
    }

    /// <summary>Podpis HMAC-SHA1 bazy w Base64 (RFC 5849 §3.4.2).</summary>
    /// <param name="baseString">Baza podpisu.</param>
    /// <param name="consumerSecret">Sekret konsumenta.</param>
    /// <param name="tokenSecret">Sekret tokenu; <c>null</c>, gdy nie ma tokenu.</param>
    public static string ComputeSignature(string baseString, string consumerSecret, string? tokenSecret)
    {
        ArgumentNullException.ThrowIfNull(baseString);
        ArgumentNullException.ThrowIfNull(consumerSecret);

        var key = PercentEncoding.Encode(consumerSecret) + "&" + PercentEncoding.Encode(tokenSecret ?? string.Empty);

        // HMAC-SHA1 wymaga protokół OAuth 1.0a używany przez USOS; nie wybieramy go sami.
        var hash = HMACSHA1.HashData(Encoding.ASCII.GetBytes(key), Encoding.ASCII.GetBytes(baseString));
        return Convert.ToBase64String(hash);
    }

    /// <summary>Wartość nagłówka <c>Authorization</c> (RFC 5849 §3.5.1), bez parametru <c>realm</c>.</summary>
    /// <param name="oauthParameters">Parametry z <see cref="CreateOAuthParameters"/>.</param>
    public static string ToAuthorizationHeader(IEnumerable<KeyValuePair<string, string>> oauthParameters)
    {
        ArgumentNullException.ThrowIfNull(oauthParameters);

        return "OAuth " + string.Join(
            ", ",
            oauthParameters.Select(p => $"{PercentEncoding.Encode(p.Key)}=\"{PercentEncoding.Encode(p.Value)}\""));
    }

    // Sortowanie po zakodowanej nazwie, a przy równych nazwach po zakodowanej wartości (§3.4.1.3.2).
    private static string NormalizeParameters(IEnumerable<KeyValuePair<string, string>> parameters) =>
        string.Join(
            '&',
            parameters
                .Select(p => (Name: PercentEncoding.Encode(p.Key), Value: PercentEncoding.Encode(p.Value)))
                .OrderBy(p => p.Name, StringComparer.Ordinal)
                .ThenBy(p => p.Value, StringComparer.Ordinal)
                .Select(p => p.Name + "=" + p.Value));

    // Schemat i host małymi literami (Uri normalizuje je sam), port tylko niestandardowy,
    // ścieżka bez query i fragmentu (§3.4.1.2).
    private static string BaseUri(Uri url) =>
        url.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);

    // Parametry z query: rozdzielone '&', nazwa i wartość dekodowane jak formularz (§3.4.1.3.1).
    private static IEnumerable<KeyValuePair<string, string>> ParseQuery(Uri url)
    {
        var query = url.GetComponents(UriComponents.Query, UriFormat.UriEscaped);
        if (query.Length == 0)
        {
            yield break;
        }

        foreach (var pair in query.Split('&'))
        {
            if (pair.Length == 0)
            {
                continue;
            }

            var separator = pair.IndexOf('=');
            yield return separator < 0
                ? new(PercentEncoding.DecodeForm(pair), string.Empty)
                : new(PercentEncoding.DecodeForm(pair[..separator]), PercentEncoding.DecodeForm(pair[(separator + 1)..]));
        }
    }

    private static string NewNonce() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
}
