using UsosMobile.Api.OAuth;

namespace UsosMobile.Api.Tests.OAuth;

public class OAuthSignerTests
{
    // RFC 5849 §3.4.1: zapytanie z parametrami w adresie i w ciele formularza.
    private static readonly Uri RfcRequestUrl = new("http://example.com/request?b5=%3D%253D&a3=a&c%40=&a2=r%20b");

    private static readonly KeyValuePair<string, string>[] RfcRequestBody =
    [
        new("c2", ""),
        new("a3", "2 q"),
    ];

    private static readonly OAuthCredentials RfcRequestCredentials =
        new("9djdj82h48djs9d2", "j49sk3j29djd", "kkk9d7dh3k39sjv7", "dh893hdasih9");

    // Baza podpisu przepisana dosłownie z RFC 5849 §3.4.1.1.
    private const string RfcRequestBaseString =
        "POST&http%3A%2F%2Fexample.com%2Frequest&a2%3Dr%2520b%26a3%3D2%2520q%26a3%3Da%26b5%3D%253D%25253D"
        + "%26c%2540%3D%26c2%3D%26oauth_consumer_key%3D9djdj82h48djs9d2%26oauth_nonce%3D7d8f3e4a"
        + "%26oauth_signature_method%3DHMAC-SHA1%26oauth_timestamp%3D137131201%26oauth_token%3Dkkk9d7dh3k39sjv7";

    // Podpis podany w RFC (bYT5CMsGcbgUdFHObYMEfcx6bsw=) nie zgadza się z tą bazą i tymi sekretami –
    // znana niespójność przykładu. Wartość policzona niezależnie (HMACSHA1 z .NET w PowerShell) z bazy powyżej.
    private const string RfcRequestSignature = "r6/TJjbCOr97/+UU0NsvSne7s5g=";

    // RFC 5849 §1.2: pobranie zdjęcia (GET), podpis podany w RFC.
    private static readonly Uri PhotosUrl = new("http://photos.example.net/photos?file=vacation.jpg&size=original");

    private static readonly OAuthCredentials PhotosCredentials =
        new("dpf43f3p2l4k3l03", "kd94hf93k423kf44", "nnch734d00sl2jdk", "pfkkdhi9sl3r4s00");

    private const string PhotosSignature = "MdpQcU8iPSUjWoN/UDMsK2sui9I=";

    private static OAuthSigner Signer(long unixSeconds, string nonce) =>
        new(FixedTimeProvider.FromUnixSeconds(unixSeconds), () => nonce);

    private static string Value(IEnumerable<KeyValuePair<string, string>> parameters, string name) =>
        Assert.Single(parameters, p => p.Key == name).Value;

    [Fact]
    public void BuildSignatureBaseString_PrzykladRfc_ZgodnaZRfc()
    {
        KeyValuePair<string, string>[] oauth =
        [
            new("oauth_consumer_key", "9djdj82h48djs9d2"),
            new("oauth_token", "kkk9d7dh3k39sjv7"),
            new("oauth_signature_method", "HMAC-SHA1"),
            new("oauth_timestamp", "137131201"),
            new("oauth_nonce", "7d8f3e4a"),
        ];

        var baseString = OAuthSigner.BuildSignatureBaseString("POST", RfcRequestUrl, RfcRequestBody.Concat(oauth));

        Assert.Equal(RfcRequestBaseString, baseString);
    }

    [Fact]
    public void ComputeSignature_PrzykladRfc_ZgodnyZWartosciaWzorcowa()
    {
        var signature = OAuthSigner.ComputeSignature(RfcRequestBaseString, "j49sk3j29djd", "dh893hdasih9");

        Assert.Equal(RfcRequestSignature, signature);
    }

    [Fact]
    public void CreateOAuthParameters_PrzykladRfc_ParametryZAdresuICialaWchodzaDoPodpisu()
    {
        var parameters = Signer(137131201, "7d8f3e4a")
            .CreateOAuthParameters("POST", RfcRequestUrl, RfcRequestBody, RfcRequestCredentials);

        Assert.Equal(RfcRequestSignature, Value(parameters, "oauth_signature"));
    }

    [Fact]
    public void CreateOAuthParameters_PrzykladZdjecRfc_PodpisZgodnyZRfc()
    {
        var parameters = Signer(137131202, "chapoH")
            .CreateOAuthParameters("GET", PhotosUrl, [], PhotosCredentials);

        Assert.Equal(PhotosSignature, Value(parameters, "oauth_signature"));
    }

    [Fact]
    public void CreateOAuthParameters_ZwracaParametryPosortowaneZPodpisemNaKoncu()
    {
        var parameters = Signer(137131202, "chapoH")
            .CreateOAuthParameters("GET", PhotosUrl, [], PhotosCredentials);

        Assert.Equal(
            new[]
            {
                "oauth_consumer_key",
                "oauth_nonce",
                "oauth_signature_method",
                "oauth_timestamp",
                "oauth_token",
                "oauth_signature",
            },
            parameters.Select(p => p.Key));
        Assert.Equal("HMAC-SHA1", Value(parameters, "oauth_signature_method"));
        Assert.Equal("137131202", Value(parameters, "oauth_timestamp"));
        Assert.Equal("chapoH", Value(parameters, "oauth_nonce"));
        Assert.DoesNotContain(parameters, p => p.Key == "oauth_version");
    }

    [Fact]
    public void CreateOAuthParameters_BezTokenu_BrakOauthTokenIKluczZPustymSekretem()
    {
        var url = new Uri("https://usosapi.polsl.pl/services/oauth/request_token");
        KeyValuePair<string, string>[] body = [new("scopes", "studies|grades")];
        var credentials = new OAuthCredentials("klucz", "sekret");

        var parameters = Signer(1_700_000_000, "abc").CreateOAuthParameters("POST", url, body, credentials);

        Assert.DoesNotContain(parameters, p => p.Key == "oauth_token");

        var withoutSignature = parameters.Where(p => p.Key != "oauth_signature");
        var expected = OAuthSigner.ComputeSignature(
            OAuthSigner.BuildSignatureBaseString("POST", url, body.Concat(withoutSignature)),
            "sekret",
            tokenSecret: "");
        Assert.Equal(expected, Value(parameters, "oauth_signature"));
    }

    [Fact]
    public void CreateOAuthParameters_DodatkoweParametry_SaWPodpisieIWKolejnosci()
    {
        var url = new Uri("https://usosapi.polsl.pl/services/oauth/request_token");
        var credentials = new OAuthCredentials("klucz", "sekret");
        KeyValuePair<string, string>[] extra = [new("oauth_callback", "oob")];

        var withCallback = Signer(1_700_000_000, "abc").CreateOAuthParameters("POST", url, [], credentials, extra);
        var withoutCallback = Signer(1_700_000_000, "abc").CreateOAuthParameters("POST", url, [], credentials);

        Assert.Equal("oauth_callback", withCallback[0].Key);
        Assert.Equal("oob", withCallback[0].Value);
        Assert.NotEqual(Value(withoutCallback, "oauth_signature"), Value(withCallback, "oauth_signature"));
    }

    [Fact]
    public void BuildSignatureBaseString_NormalizujeAdres()
    {
        // Schemat i host małymi literami, domyślny port pominięty, fragment i query poza adresem.
        var url = new Uri("HTTPS://UsosApi.Polsl.PL:443/services/users/user?fields=id#x");

        var baseString = OAuthSigner.BuildSignatureBaseString("post", url, []);

        Assert.Equal("POST&https%3A%2F%2Fusosapi.polsl.pl%2Fservices%2Fusers%2Fuser&fields%3Did", baseString);
    }

    [Fact]
    public void BuildSignatureBaseString_NiestandardowyPort_ZostajeWAdresie()
    {
        var url = new Uri("http://example.com:8080/request");

        var baseString = OAuthSigner.BuildSignatureBaseString("GET", url, []);

        Assert.Equal("GET&http%3A%2F%2Fexample.com%3A8080%2Frequest&", baseString);
    }

    [Fact]
    public void BuildSignatureBaseString_SpacjaIPlusWCiele_KodowaneJakoProcent()
    {
        var url = new Uri("https://usosapi.polsl.pl/services/x");
        KeyValuePair<string, string>[] body = [new("fields", "id|first_name"), new("q", "a b+c")];

        var baseString = OAuthSigner.BuildSignatureBaseString("POST", url, body);

        // Wartość kodowana dwukrotnie: raz przy normalizacji parametrów, drugi raz w bazie.
        Assert.EndsWith("&fields%3Did%257Cfirst_name%26q%3Da%2520b%252Bc", baseString);
    }

    [Fact]
    public void ToAuthorizationHeader_KodujeWartosciWCudzyslowach()
    {
        var parameters = Signer(137131202, "chapoH")
            .CreateOAuthParameters("GET", PhotosUrl, [], PhotosCredentials);

        var header = OAuthSigner.ToAuthorizationHeader(parameters);

        Assert.Equal(
            "OAuth oauth_consumer_key=\"dpf43f3p2l4k3l03\", oauth_nonce=\"chapoH\", "
            + "oauth_signature_method=\"HMAC-SHA1\", oauth_timestamp=\"137131202\", "
            + "oauth_token=\"nnch734d00sl2jdk\", oauth_signature=\"MdpQcU8iPSUjWoN%2FUDMsK2sui9I%3D\"",
            header);
    }

    [Fact]
    public void DomyslnyNonce_JestLosowyISzesnastkowy()
    {
        var signer = new OAuthSigner();
        var url = new Uri("https://usosapi.polsl.pl/services/x");
        var credentials = new OAuthCredentials("klucz", "sekret");

        var first = Value(signer.CreateOAuthParameters("POST", url, [], credentials), "oauth_nonce");
        var second = Value(signer.CreateOAuthParameters("POST", url, [], credentials), "oauth_nonce");

        Assert.NotEqual(first, second);
        Assert.Matches("^[0-9A-F]{32}$", first);
    }

    [Fact]
    public void Bezpieczenstwo_SekretyNieTrafiajaDoNaglowkaAniBazyPodpisu()
    {
        // Sekrety służą tylko jako klucz HMAC; serwer dostaje podpis, nigdy same sekrety.
        const string consumerSecret = "TAJNY-SEKRET-KONSUMENTA";
        const string tokenSecret = "TAJNY-SEKRET-TOKENU";
        var credentials = new OAuthCredentials("klucz", consumerSecret, "token", tokenSecret);
        var url = new Uri("https://usosapi.polsl.pl/services/users/user?fields=id");
        KeyValuePair<string, string>[] body = [new("format", "json")];

        var parameters = Signer(1_700_000_000, "abc").CreateOAuthParameters("POST", url, body, credentials);
        var header = OAuthSigner.ToAuthorizationHeader(parameters);
        var baseString = OAuthSigner.BuildSignatureBaseString(
            "POST", url, body.Concat(parameters.Where(p => p.Key != "oauth_signature")));

        foreach (var secret in new[] { consumerSecret, tokenSecret })
        {
            Assert.DoesNotContain(secret, header);
            Assert.DoesNotContain(secret, baseString);
            Assert.DoesNotContain(parameters, p => p.Value.Contains(secret, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("metoda")]
    [InlineData("sciezka")]
    [InlineData("host")]
    [InlineData("wartosc w adresie")]
    [InlineData("wartosc w ciele")]
    [InlineData("dodatkowy parametr")]
    [InlineData("inny token")]
    public void Bezpieczenstwo_ZmianaZapytania_ZmieniaPodpis(string change)
    {
        // Podpis chroni treść zapytania: podmiana czegokolwiek po drodze daje inny podpis i odrzucenie przez serwer.
        var method = "POST";
        var url = new Uri("https://usosapi.polsl.pl/services/grades/terms2?term_ids=2025Z");
        var body = new List<KeyValuePair<string, string>> { new("fields", "value_symbol") };
        var credentials = new OAuthCredentials("klucz", "sekret", "token", "sekret-tokenu");

        var original = Value(
            Signer(1_700_000_000, "abc").CreateOAuthParameters(method, url, body, credentials),
            "oauth_signature");

        switch (change)
        {
            case "metoda":
                method = "GET";
                break;
            case "sciezka":
                url = new Uri("https://usosapi.polsl.pl/services/grades/terms?term_ids=2025Z");
                break;
            case "host":
                url = new Uri("https://usosapi.example.com/services/grades/terms2?term_ids=2025Z");
                break;
            case "wartosc w adresie":
                url = new Uri("https://usosapi.polsl.pl/services/grades/terms2?term_ids=2025L");
                break;
            case "wartosc w ciele":
                body[0] = new("fields", "value_symbol|passes");
                break;
            case "dodatkowy parametr":
                body.Add(new("user_id", "1"));
                break;
            case "inny token":
                credentials = credentials with { Token = "inny-token" };
                break;
            default:
                Assert.Fail($"Nieznany wariant: {change}");
                break;
        }

        var changed = Value(
            Signer(1_700_000_000, "abc").CreateOAuthParameters(method, url, body, credentials),
            "oauth_signature");

        Assert.NotEqual(original, changed);
    }

    [Fact]
    public void Bezpieczenstwo_DomyslnyNonce_NiePowtarzaSie()
    {
        // Powtórzony nonce pozwoliłby serwerowi przyjąć ponownie przechwycone zapytanie (albo odrzucić nasze).
        var signer = new OAuthSigner();
        var url = new Uri("https://usosapi.polsl.pl/services/x");
        var credentials = new OAuthCredentials("klucz", "sekret");
        var nonces = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < 1000; i++)
        {
            Assert.True(nonces.Add(Value(signer.CreateOAuthParameters("POST", url, [], credentials), "oauth_nonce")));
        }
    }

    [Fact]
    public void OAuthCredentials_ToString_NieZawieraSekretow()
    {
        var text = RfcRequestCredentials.ToString();

        Assert.DoesNotContain("9djdj82h48djs9d2", text);
        Assert.DoesNotContain("j49sk3j29djd", text);
        Assert.DoesNotContain("kkk9d7dh3k39sjv7", text);
        Assert.DoesNotContain("dh893hdasih9", text);
    }
}
