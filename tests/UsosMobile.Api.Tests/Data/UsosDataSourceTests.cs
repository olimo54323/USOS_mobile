using System.Net;
using UsosMobile.Api.Client;
using UsosMobile.Api.Configuration;
using UsosMobile.Api.Data;
using UsosMobile.Api.OAuth;
using UsosMobile.Api.Tests.Client;
using UsosMobile.Api.Tests.OAuth;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Usos;

namespace UsosMobile.Api.Tests.Data;

public class UsosDataSourceTests
{
    private static readonly UsosUniversity Polsl =
        new("polsl", "Politechnika Śląska w Gliwicach", new Uri("https://usosapi.polsl.pl/"), "KLUCZ", "SEKRET");

    private static readonly UsosSession Session = new("polsl", new AccessToken("ACC-TOKEN", "ACC-SECRET"));

    private readonly SessionStore _store = new();
    private readonly AuthService _auth;

    public UsosDataSourceTests()
    {
        _auth = new AuthService(_store, new NoSignInFlow());
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private UsosDataSource DataSource(FakeHttpMessageHandler handler, UsosConfiguration? configuration = null) =>
        new(
            configuration ?? UsosConfiguration.Valid(new UsosOptions([Polsl], Polsl)),
            _auth,
            new FakeHttpClientFactory(handler),
            new OAuthSigner(FixedTimeProvider.FromUnixSeconds(1_700_000_000), () => "staly-nonce"),
            new UsosRequestLimiter());

    private async Task SignInAsync(UsosSession? session = null)
    {
        await _store.SaveAsync(session ?? Session);
        await _auth.InitializeAsync();
    }

    [Fact]
    public async Task Uzytkownik_ZapytanieZTokenemSesjiIPolami()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("users_user.json"));

        await DataSource(handler).GetCurrentUserAsync(Ct);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/users/user"), request.Url);
        Assert.Equal("fields=" + Uri.EscapeDataString("id|first_name|last_name|student_number"), request.Body);
        Assert.Contains("oauth_token=\"ACC-TOKEN\"", request.Authorization);
        Assert.Contains("oauth_consumer_key=\"KLUCZ\"", request.Authorization);
        Assert.DoesNotContain("ACC-SECRET", request.Authorization);
    }

    [Fact]
    public async Task Uzytkownik_MapowanieZFixture()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("users_user.json"));

        var user = await DataSource(handler).GetCurrentUserAsync(Ct);

        Assert.Equal(new UserProfile("123456", "Jan", "Kowalski", "300001"), user);
        Assert.Equal("Jan Kowalski", user.FullName);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"\"")]
    public async Task Uzytkownik_BezNumeruAlbumu_Null(string studentNumber)
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(
            HttpStatusCode.OK,
            $$"""{"id":"1","first_name":"Anna","last_name":"Nowak","student_number":{{studentNumber}}}""");

        var user = await DataSource(handler).GetCurrentUserAsync(Ct);

        Assert.Null(user.StudentNumber);
    }

    [Fact]
    public async Task Semestry_MapowanieZFixture()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("terms_index.json"));

        var terms = await DataSource(handler).GetTermsAsync(activeOnly: false, Ct);

        Assert.Equal(2, terms.Count);
        Assert.Equal(
            new AcademicTerm(
                "2024/2025-L",
                new LocalizedText("Semestr letni 2024/2025", "Summer semester 2024/2025"),
                new DateOnly(2025, 2, 24),
                new DateOnly(2025, 6, 15),
                new DateOnly(2025, 9, 30),
                IsActive: false),
            terms[0]);
        Assert.True(terms[1].IsActive);
        Assert.Equal("Semestr zimowy 2025/2026", terms[1].Name.Get("en"));
    }

    [Theory]
    [InlineData(true, "active_only=true")]
    [InlineData(false, "active_only=false")]
    public async Task Semestry_ParametrActiveOnly(bool activeOnly, string expectedBody)
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, "[]");

        var terms = await DataSource(handler).GetTermsAsync(activeOnly, Ct);

        Assert.Empty(terms);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/terms/terms_index"), request.Url);
        Assert.Equal(expectedBody, request.Body);
    }

    [Fact]
    public async Task Semestry_ZlaData_InvalidResponse()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(
            HttpStatusCode.OK,
            """[{"id":"X","name":null,"start_date":"01.10.2025","end_date":"2026-02-01","finish_date":"2026-02-23","is_active":true}]""");

        var error = await Assert.ThrowsAsync<UsosApiException>(
            () => DataSource(handler).GetTermsAsync(activeOnly: true, Ct));

        Assert.Equal(UsosErrorKind.InvalidResponse, error.Kind);
    }

    [Fact]
    public async Task Odpowiedz401_KonczySesjeIRzucaDalej()
    {
        await SignInAsync();
        var expired = new List<AuthStateChangeReason>();
        _auth.StateChanged += (_, e) => expired.Add(e.Reason);
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.Unauthorized, Fixture("error_401.json"));

        var error = await Assert.ThrowsAsync<UsosApiException>(() => DataSource(handler).GetCurrentUserAsync(Ct));

        Assert.Equal(UsosErrorKind.Unauthorized, error.Kind);
        Assert.False(_auth.IsSignedIn);
        Assert.Null(_store.Stored);
        Assert.Equal(new[] { AuthStateChangeReason.Expired }, expired);
    }

    [Fact]
    public async Task InnyBlad_SesjaZostaje()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.InternalServerError, "{}");

        var error = await Assert.ThrowsAsync<UsosApiException>(() => DataSource(handler).GetCurrentUserAsync(Ct));

        Assert.Equal(UsosErrorKind.Server, error.Kind);
        Assert.True(_auth.IsSignedIn);
    }

    [Fact]
    public async Task BezSesji_InvalidOperationBezZapytania()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("users_user.json"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => DataSource(handler).GetCurrentUserAsync(Ct));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task UczelniaSesjiSpozaKonfiguracji_InvalidOperationBezZapytania()
    {
        await SignInAsync(new UsosSession("uw", new AccessToken("T", "S")));
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("users_user.json"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => DataSource(handler).GetCurrentUserAsync(Ct));

        Assert.Empty(handler.Requests);
    }

    // Magazyn sesji w pamięci (wzorzec z Core.Tests – tamte klasy są internal).
    private sealed class SessionStore : ITokenStore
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

    // Logowanie nie jest częścią tych testów – sesję wczytuje InitializeAsync.
    private sealed class NoSignInFlow : IUsosAuthorizationFlow
    {
        public Task<AuthorizationRequest> StartAsync(string universityId, Uri? callbackUrl, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Test nie loguje się.");

        public Task<AccessToken> CompleteAsync(AuthorizationRequest request, string verifier, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Test nie loguje się.");
    }
}
