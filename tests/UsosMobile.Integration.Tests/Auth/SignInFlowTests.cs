using System.Text.Json.Serialization;
using UsosMobile.Api.Auth;
using UsosMobile.Api.Client;
using UsosMobile.Api.Configuration;
using UsosMobile.Api.OAuth;
using UsosMobile.Core.Auth;
using UsosMobile.Integration.Tests.Fakes;

namespace UsosMobile.Integration.Tests.Auth;

// Pełny przepływ logowania na fałszywym USOS: AuthService + prawdziwy UsosAuthenticator i UsosClient
// (podpis, HTTPS, odczyt odpowiedzi), magazyn w pamięci zamiast SecureStorage.
public class SignInFlowTests
{
    private static readonly UsosUniversity Polsl =
        new("polsl", "Politechnika Śląska", new Uri("https://usosapi.polsl.pl/"), "KLUCZ", "SEKRET");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly FakeUsosServer _server = new();
    private readonly InMemoryTokenStore _store = new();

    private UsosAuthenticator Authenticator() =>
        new(
            UsosConfiguration.Valid(new UsosOptions([Polsl], Polsl)),
            new SingleHandlerFactory(_server),
            new OAuthSigner(),
            new UsosRequestLimiter());

    // Nowa usługa na tym samym magazynie = kolejne uruchomienie aplikacji.
    private async Task<AuthService> StartApp(List<AuthStateChangedEventArgs>? events = null)
    {
        var service = new AuthService(_store, Authenticator());
        if (events is not null)
        {
            service.StateChanged += (_, e) => events.Add(e);
        }

        await service.InitializeAsync();
        return service;
    }

    private Task<UserDto> GetUser(UsosSession session) =>
        new UsosClient(new HttpClient(_server, disposeHandler: false), new OAuthSigner(), new UsosRequestLimiter())
            .CallAsync(
                Polsl.BaseUrl,
                "users/user",
                [new("fields", "id|first_name")],
                new OAuthCredentials(Polsl.ConsumerKey, Polsl.ConsumerSecret, session.AccessToken.Token, session.AccessToken.Secret),
                FlowJsonContext.Default.UserDto,
                Ct);

    [Fact]
    public async Task Logowanie_Restart_Zapytanie_401_Niezalogowany()
    {
        // 1. Pierwsze uruchomienie: brak sesji.
        var first = await StartApp();
        Assert.False(first.IsSignedIn);

        // 2. Logowanie: request token → strona zgody → verifier z adresu powrotu → access token.
        var request = await first.BeginSignInAsync("polsl", new Uri("usosmobile://auth"), Ct);
        Assert.Equal("https://usosapi.polsl.pl/services/oauth/authorize?oauth_token=REQ-TOKEN", request.AuthorizeUrl.AbsoluteUri);

        var session = await first.CompleteSignInAsync(request, FakeUsosServer.Verifier, returnedToken: request.RequestToken, Ct);
        Assert.Equal(new AccessToken(FakeUsosServer.AccessToken, FakeUsosServer.AccessSecret), session.AccessToken);
        Assert.Equal(session, _store.Stored);

        // 3. Restart: sesja wczytana z magazynu.
        var events = new List<AuthStateChangedEventArgs>();
        var second = await StartApp(events);
        Assert.Equal(session, second.Session);

        // 4. Zapytanie podpisane tokenem z sesji.
        var user = await GetUser(second.Session!);
        Assert.Equal("Jan", user.FirstName);

        // 5. USOS cofa token: 401 → sesja usunięta, stan „niezalogowany”.
        _server.RevokeAccessToken();
        var ex = await Assert.ThrowsAsync<UsosApiException>(() => GetUser(session));
        Assert.Equal(UsosErrorKind.Unauthorized, ex.Kind);

        Assert.True(await second.HandleUnauthorizedAsync(session));
        Assert.False(second.IsSignedIn);
        Assert.Null(_store.Stored);
        Assert.Equal(AuthStateChangeReason.Expired, Assert.Single(events).Reason);

        // 6. Kolejny restart: nadal niezalogowany.
        Assert.False((await StartApp()).IsSignedIn);
    }

    [Fact]
    public async Task Wylogowanie_CzysciMagazyn_PoRestarcieNiezalogowany()
    {
        var app = await StartApp();
        var request = await app.BeginSignInAsync("polsl", callbackUrl: null, Ct);
        await app.CompleteSignInAsync(request, FakeUsosServer.Verifier, cancellationToken: Ct);

        await app.SignOutAsync();

        Assert.Null(_store.Stored);
        Assert.False((await StartApp()).IsSignedIn);
    }

    private sealed class InMemoryTokenStore : ITokenStore
    {
        public UsosSession? Stored { get; private set; }

        public Task<UsosSession?> LoadAsync() => Task.FromResult(Stored);

        public Task SaveAsync(UsosSession session)
        {
            Stored = session;
            return Task.CompletedTask;
        }

        public Task ClearAsync()
        {
            Stored = null;
            return Task.CompletedTask;
        }
    }
}

public sealed record UserDto(string Id, string FirstName);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(UserDto))]
internal sealed partial class FlowJsonContext : JsonSerializerContext
{
}
