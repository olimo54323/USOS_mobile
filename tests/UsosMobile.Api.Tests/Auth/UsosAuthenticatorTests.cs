using System.Net;
using UsosMobile.Api.Auth;
using UsosMobile.Api.Client;
using UsosMobile.Api.Configuration;
using UsosMobile.Api.OAuth;
using UsosMobile.Api.Tests.Client;
using UsosMobile.Api.Tests.OAuth;
using UsosMobile.Core.Auth;

namespace UsosMobile.Api.Tests.Auth;

public class UsosAuthenticatorTests
{
    private const string RequestTokenResponse =
        "oauth_token=REQ-TOKEN&oauth_token_secret=REQ-SECRET&oauth_callback_confirmed=true";

    private const string AccessTokenResponse = "oauth_token=ACC-TOKEN&oauth_token_secret=ACC-SECRET";

    private static readonly Uri RequestTokenUrl = new("https://usosapi.polsl.pl/services/oauth/request_token");
    private static readonly Uri AccessTokenUrl = new("https://usosapi.polsl.pl/services/oauth/access_token");
    private static readonly Uri Callback = new("usosmobile://auth");

    private static readonly UsosUniversity Polsl =
        new("polsl", "Politechnika Śląska", new Uri("https://usosapi.polsl.pl/"), "KLUCZ", "SEKRET");

    private static readonly AuthorizationRequest Request =
        new("polsl", "REQ-TOKEN", "REQ-SECRET", new Uri("https://usosapi.polsl.pl/services/oauth/authorize?oauth_token=REQ-TOKEN"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static OAuthSigner FixedSigner() =>
        new(FixedTimeProvider.FromUnixSeconds(1_700_000_000), () => "staly-nonce");

    private static UsosAuthenticator Authenticator(
        FakeHttpMessageHandler handler,
        UsosConfiguration? configuration = null) =>
        new(
            configuration ?? UsosConfiguration.Valid(new UsosOptions([Polsl], Polsl)),
            new FakeHttpClientFactory(handler),
            FixedSigner(),
            new UsosRequestLimiter());

    // Nagłówek "OAuth k="v", ..." → słownik z odkodowanymi wartościami.
    private static Dictionary<string, string> ParseHeader(string? header)
    {
        Assert.NotNull(header);
        Assert.StartsWith("OAuth ", header);

        return header["OAuth ".Length..]
            .Split(", ")
            .Select(part => part.Split('=', 2))
            .ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1].Trim('"')));
    }

    [Fact]
    public async Task Start_RequestToken_PostZeScopesICallbackiemBezTokenu()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, RequestTokenResponse, "text/plain");

        await Authenticator(handler).StartAsync("polsl", Callback, Ct);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(RequestTokenUrl, request.Url);
        Assert.Equal("scopes=" + Uri.EscapeDataString(UsosAuthenticator.Scopes), request.Body);

        var oauth = ParseHeader(request.Authorization);
        Assert.Equal(Callback.AbsoluteUri, oauth["oauth_callback"]);
        Assert.Equal("KLUCZ", oauth["oauth_consumer_key"]);
        Assert.False(oauth.ContainsKey("oauth_token"));
    }

    [Fact]
    public async Task Start_BezAdresuPowrotu_TrybPinOob()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, RequestTokenResponse, "text/plain");

        await Authenticator(handler).StartAsync("polsl", callbackUrl: null, Ct);

        Assert.Equal("oob", ParseHeader(Assert.Single(handler.Requests).Authorization)["oauth_callback"]);
    }

    [Fact]
    public async Task Start_PodpisZgodnyZOAuthSigner()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, RequestTokenResponse, "text/plain");

        await Authenticator(handler).StartAsync("polsl", Callback, Ct);

        var expected = OAuthSigner.ToAuthorizationHeader(FixedSigner().CreateOAuthParameters(
            "POST",
            RequestTokenUrl,
            [new("scopes", UsosAuthenticator.Scopes)],
            new OAuthCredentials("KLUCZ", "SEKRET"),
            [new("oauth_callback", Callback.AbsoluteUri)]));
        Assert.Equal(expected, Assert.Single(handler.Requests).Authorization);
    }

    [Fact]
    public async Task Start_OdczytujeTokenIAdresStronyZgody()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, RequestTokenResponse, "text/plain");

        // Wielkość liter w Id bez znaczenia; w wyniku Id z konfiguracji.
        var result = await Authenticator(handler).StartAsync("POLSL", Callback, Ct);

        Assert.Equal("polsl", result.UniversityId);
        Assert.Equal("REQ-TOKEN", result.RequestToken);
        Assert.Equal("REQ-SECRET", result.RequestTokenSecret);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/oauth/authorize?oauth_token=REQ-TOKEN"), result.AuthorizeUrl);
    }

    [Fact]
    public async Task Start_WartosciZakodowane_SaOdkodowaneIPonownieKodowaneWAdresie()
    {
        var handler = FakeHttpMessageHandler.Returning(
            HttpStatusCode.OK, "oauth_token=a%2Bb&oauth_token_secret=c%3Dd", "text/plain");

        var result = await Authenticator(handler).StartAsync("polsl", Callback, Ct);

        Assert.Equal("a+b", result.RequestToken);
        Assert.Equal("c=d", result.RequestTokenSecret);
        Assert.EndsWith("?oauth_token=a%2Bb", result.AuthorizeUrl.AbsoluteUri);
    }

    [Fact]
    public async Task Complete_AccessToken_PodpisanyRequestTokenemZVerifierem()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, AccessTokenResponse, "text/plain");

        await Authenticator(handler).CompleteAsync(Request, "VERIFIER", Ct);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(AccessTokenUrl, request.Url);
        Assert.Equal("", request.Body);

        var oauth = ParseHeader(request.Authorization);
        Assert.Equal("REQ-TOKEN", oauth["oauth_token"]);
        Assert.Equal("VERIFIER", oauth["oauth_verifier"]);

        // Podpis z sekretem tymczasowego tokenu.
        var expected = OAuthSigner.ToAuthorizationHeader(FixedSigner().CreateOAuthParameters(
            "POST",
            AccessTokenUrl,
            [],
            new OAuthCredentials("KLUCZ", "SEKRET", "REQ-TOKEN", "REQ-SECRET"),
            [new("oauth_verifier", "VERIFIER")]));
        Assert.Equal(expected, request.Authorization);
    }

    [Fact]
    public async Task Complete_OdczytujeAccessToken()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, AccessTokenResponse, "text/plain");

        var token = await Authenticator(handler).CompleteAsync(Request, "VERIFIER", Ct);

        Assert.Equal(new AccessToken("ACC-TOKEN", "ACC-SECRET"), token);
    }

    [Fact]
    public async Task Blad401_DajeUnauthorized()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.Unauthorized, """{"message": "Invalid signature."}""");

        var ex = await Assert.ThrowsAsync<UsosApiException>(() => Authenticator(handler).StartAsync("polsl", Callback, Ct));

        Assert.Equal(UsosErrorKind.Unauthorized, ex.Kind);
        Assert.Equal("oauth/request_token", ex.Method);
    }

    [Theory]
    [InlineData("oauth_token=REQ-TOKEN")]
    [InlineData("oauth_token_secret=REQ-SECRET")]
    [InlineData("oauth_token=&oauth_token_secret=REQ-SECRET")]
    [InlineData("")]
    [InlineData("<html>OK</html>")]
    public async Task BrakPolWOdpowiedzi_DajeInvalidResponse(string body)
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, body, "text/plain");

        var ex = await Assert.ThrowsAsync<UsosApiException>(() => Authenticator(handler).StartAsync("polsl", Callback, Ct));

        Assert.Equal(UsosErrorKind.InvalidResponse, ex.Kind);
    }

    [Fact]
    public async Task NieznanaUczelnia_ArgumentExceptionBezZapytania()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, RequestTokenResponse, "text/plain");

        await Assert.ThrowsAsync<ArgumentException>(() => Authenticator(handler).StartAsync("uw", Callback, Ct));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task BrakKonfiguracji_CzytelnyBladBezZapytania()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, RequestTokenResponse, "text/plain");
        var authenticator = Authenticator(handler, UsosConfiguration.Invalid(["Brak pliku sekretów."]));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => authenticator.StartAsync("polsl", Callback, Ct));

        Assert.Contains("konfiguracji USOS", ex.Message);
        Assert.Empty(handler.Requests);
    }
}
