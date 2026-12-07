using UsosMobile.Api.Auth;
using UsosMobile.Api.Client;
using UsosMobile.Api.Configuration;
using UsosMobile.Api.Data;
using UsosMobile.Api.OAuth;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Settings;
using UsosMobile.Integration.Tests.Fakes;
using UsosMobile.Presentation.Auth;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.More;
using static UsosMobile.Integration.Tests.Fakes.FakeModule;

namespace UsosMobile.Integration.Tests.EndToEnd;

// Test e2e etapu E3: gość → „Zaloguj” → zgoda w przeglądarce → dane w „Więcej” → restart → 401.
// Prawdziwe AuthService, UsosAuthenticator, UsosDataSource, UsosClient (podpis, HTTPS), SignInCoordinator,
// BrowserAuthSession, AuthGate, LoginViewModel i MoreViewModel; fałszywe są USOS (bez sieci), przeglądarka
// i usługi MAUI. „Restart” = nowe instancje wszystkiego na tym samym magazynie sesji i ustawień.
public sealed class SignInScenarioTests
{
    private const string UniversityName = "Politechnika Śląska w Gliwicach";

    private static readonly UsosUniversity Polsl =
        new("polsl", UniversityName, new Uri("https://usosapi.polsl.pl/"), "KLUCZ", "SEKRET");

    // Zakładka wymagająca logowania (pierwsza – tu wraca aplikacja po zalogowaniu) i „Więcej” dla gościa.
    private static readonly NavigationEntry TimetableTab =
        new("timetable", "Key_timetable", typeof(object), NavigationPlacement.Tab, 10, RequiresSignIn: true);

    private readonly FakeUsosServer _server = new();
    private readonly InMemoryTokenStore _tokens = new();
    private readonly InMemorySettingsStore _settings = new();

    private enum BrowserAction
    {
        // Użytkownik zgadza się na stronie USOS – przeglądarka otwiera adres powrotu.
        Approve,

        // Użytkownik zamyka kartę strzałką wstecz – aplikacja wraca na ekran bez adresu powrotu.
        Close,
    }

    // Jedno „uruchomienie aplikacji”: usługi złożone tak jak w MauiProgram, ale bez MAUI.
    private sealed class AppSession
    {
        public AppSession(FakeUsosServer server, InMemoryTokenStore tokens, InMemorySettingsStore settings)
        {
            var configuration = UsosConfiguration.Valid(new UsosOptions([Polsl], Polsl));
            var http = new SingleHandlerFactory(server);
            var signer = new OAuthSigner();
            var limiter = new UsosRequestLimiter();
            var universities = new FakeUniversityDirectory();

            Auth = new AuthService(tokens, new UsosAuthenticator(configuration, http, signer, limiter));
            Browser = new CallbackBrowser(BrowserSession);
            Catalog = new ModuleCatalog(
            [
                new FakeModule("timetable", TimetableTab),
                new FakeModule("more", Tab("more") with { Order = 90 }),
            ]);
            Gate = new AuthGate(Auth, Catalog, Navigation);
            Login = new LoginViewModel(new SignInCoordinator(Auth, Browser), universities, settings, Auth, Localization);
            More = new MoreViewModel(
                Catalog,
                Localization,
                Navigation,
                Auth,
                universities,
                new UsosDataSource(configuration, Auth, http, signer, limiter));
        }

        public AuthService Auth { get; }

        public BrowserAuthSession BrowserSession { get; } = new();

        public CallbackBrowser Browser { get; }

        public ModuleCatalog Catalog { get; }

        public FakeNavigationService Navigation { get; } = new();

        public FakeLocalizationService Localization { get; } = new();

        public AuthGate Gate { get; }

        public LoginViewModel Login { get; }

        public MoreViewModel More { get; }
    }

    // Przeglądarka jak w aplikacji: czeka przez BrowserAuthSession, a „Android” podaje adres powrotu
    // (WebAuthenticationCallbackActivity → Complete) albo zgłasza powrót okna (App → AppResumed).
    private sealed class CallbackBrowser(BrowserAuthSession session) : IExternalBrowser
    {
        public BrowserAction Action { get; set; } = BrowserAction.Approve;

        public List<Uri> Opened { get; } = [];

        public Task<IReadOnlyDictionary<string, string>?> AuthenticateAsync(Uri url, Uri callbackUrl, CancellationToken cancellationToken)
        {
            var result = session.Begin(callbackUrl, cancellationToken);
            Opened.Add(url);

            if (Action == BrowserAction.Approve)
            {
                // USOS przekierowuje na adres powrotu z request tokenem ze strony zgody i verifierem.
                var requestToken = url.Query.TrimStart('?').Split('&')
                    .Select(p => p.Split('=', 2))
                    .Single(p => p[0] == "oauth_token")[1];
                session.Complete(new Uri(
                    $"{AuthCallback.Scheme}://{AuthCallback.Host}?oauth_token={requestToken}&oauth_verifier={FakeUsosServer.Verifier}"));
            }

            session.AppResumed();
            return result;
        }

        public Task OpenAsync(Uri url, CancellationToken cancellationToken)
        {
            Opened.Add(url);
            return Task.CompletedTask;
        }
    }

    private async Task<AppSession> StartAsync()
    {
        var app = new AppSession(_server, _tokens, _settings);
        await app.Gate.InitializeAsync();
        return app;
    }

    private static async Task SignInAsync(AppSession app)
    {
        await app.Login.SignInCommand.ExecuteAsync(null);
        Assert.True(app.Auth.IsSignedIn);
    }

    [Fact]
    public async Task Gosc_Zaloguj_DaneWWiecej_RestartZachowujeSesje()
    {
        // 1. Pierwsze uruchomienie: gość, zakładki zablokowane, ekran logowania na stosie „Więcej”.
        var first = await StartAsync();
        Assert.True(first.More.IsGuest);
        Assert.False(first.Gate.IsTabEnabled(TimetableTab));
        Assert.Equal(first.Gate.LoginRoute, first.Navigation.Routes.Last());
        Assert.Equal("pl:More_Guest", first.More.AccountTitle);

        // 2. „Zaloguj”: strona zgody USOS, powrót, access token zapisany.
        await first.Login.SignInCommand.ExecuteAsync(null);

        Assert.False(first.Login.HasMessage);
        Assert.False(first.Login.IsBusy);
        Assert.Equal(
            "https://usosapi.polsl.pl/services/oauth/authorize?oauth_token=REQ-TOKEN",
            Assert.Single(first.Browser.Opened).AbsoluteUri);
        Assert.Equal(new AccessToken(FakeUsosServer.AccessToken, FakeUsosServer.AccessSecret), _tokens.Stored?.AccessToken);
        Assert.Equal("polsl", _settings.GetString(SettingsKeys.University));
        Assert.False(first.BrowserSession.IsWaiting);

        // 3. Zakładki odblokowane, aplikacja wraca do pierwszej zakładki.
        Assert.True(first.Gate.IsTabEnabled(TimetableTab));
        Assert.Equal("//timetable", first.Navigation.Routes.Last());

        // 4. „Więcej”: imię i nazwisko, numer albumu i uczelnia.
        await first.More.LoadProfileCommand.ExecuteAsync(null);
        Assert.True(first.More.IsSignedIn);
        Assert.Equal("Jan Kowalski", first.More.AccountTitle);
        Assert.Equal($"pl:More_StudentNumber · {UniversityName}", first.More.AccountDetail);

        // 5. Restart: sesja z magazynu, bez ekranu logowania, dane pobrane ponownie.
        var second = await StartAsync();
        Assert.True(second.Auth.IsSignedIn);
        Assert.True(second.Gate.IsTabEnabled(TimetableTab));
        Assert.DoesNotContain(second.Gate.LoginRoute, second.Navigation.Routes);

        await second.More.LoadProfileCommand.ExecuteAsync(null);
        Assert.Equal("Jan Kowalski", second.More.AccountTitle);
        Assert.Equal(2, _server.UserRequests);
    }

    [Fact]
    public async Task TokenCofniety_401_StanGosciaIPustyMagazyn()
    {
        var first = await StartAsync();
        await SignInAsync(first);

        // Restart, a w międzyczasie USOS cofnął token (np. użytkownik usunął dostęp na stronie USOS).
        _server.RevokeAccessToken();
        var second = await StartAsync();
        Assert.True(second.Auth.IsSignedIn);

        await second.More.LoadProfileCommand.ExecuteAsync(null);

        Assert.False(second.Auth.IsSignedIn);
        Assert.Null(_tokens.Stored);
        Assert.True(second.More.IsGuest);
        Assert.Equal("pl:More_Guest", second.More.AccountTitle);
        Assert.False(second.Gate.IsTabEnabled(TimetableTab));
        Assert.Equal(second.Gate.LoginRoute, second.Navigation.Routes.Last());

        // Kolejny restart: nadal gość.
        Assert.False((await StartAsync()).Auth.IsSignedIn);
    }

    [Fact]
    public async Task ZamkniecieKarty_LogowanieAnulowaneBezKomunikatu()
    {
        var app = await StartAsync();
        app.Browser.Action = BrowserAction.Close;

        await app.Login.SignInCommand.ExecuteAsync(null);

        Assert.False(app.Login.IsBusy);
        Assert.False(app.Login.HasMessage);
        Assert.False(app.Auth.IsSignedIn);
        Assert.Null(_tokens.Stored);
        Assert.False(app.BrowserSession.IsWaiting);
        Assert.True(app.More.IsGuest);

        // Kolejna próba ze zgodą przechodzi normalnie.
        app.Browser.Action = BrowserAction.Approve;
        await SignInAsync(app);
    }

    [Fact]
    public async Task BrakSieci_SesjaZostaje_PoPowrocieSieciDane()
    {
        var app = await StartAsync();
        await SignInAsync(app);

        _server.Offline = true;
        await app.More.LoadProfileCommand.ExecuteAsync(null);

        Assert.True(app.Auth.IsSignedIn);
        Assert.NotNull(_tokens.Stored);
        Assert.Equal(UniversityName, app.More.AccountTitle);
        Assert.False(app.More.HasAccountDetail);

        _server.Offline = false;
        await app.More.LoadProfileCommand.ExecuteAsync(null);

        Assert.Equal("Jan Kowalski", app.More.AccountTitle);
    }
}
