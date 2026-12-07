using UsosMobile.Core.Auth;
using UsosMobile.Presentation.Auth;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Tests.Modularity;
using static UsosMobile.Presentation.Tests.Modularity.FakeModule;

namespace UsosMobile.Presentation.Tests.Auth;

public class AuthGateTests
{
    private static readonly UsosSession Session = new("polsl", new AccessToken("T", "S"));

    private static readonly NavigationEntry Timetable = Tab("timetable", order: 10, requiresSignIn: true);
    private static readonly NavigationEntry Rooms = Tab("rooms", order: 30, requiresSignIn: true);
    private static readonly NavigationEntry MoreTab = Tab("more", order: 100);

    private readonly InMemoryTokenStore _store = new();
    private readonly FakeNavigationService _navigation = new();
    private readonly AuthService _auth;
    private readonly AuthGate _gate;
    private int _changedCount;

    public AuthGateTests()
    {
        _auth = new AuthService(_store, new FakeAuthorizationFlow());
        _gate = new AuthGate(
            _auth,
            new ModuleCatalog([new FakeModule("tabs", MoreTab, Rooms, Timetable)]),
            _navigation);
        _gate.Changed += (_, _) => _changedCount++;
    }

    private Task SignInAsync() =>
        _auth.CompleteSignInAsync(
            new AuthorizationRequest("polsl", "REQ-TOKEN", "REQ-SECRET", FakeAuthorizationFlow.AuthorizeUrl),
            "VERIFIER",
            cancellationToken: TestContext.Current.CancellationToken);

    [Fact]
    public void PrzedWczytaniemSesji_ZakladkiWymagajaceLogowaniaNieaktywne()
    {
        Assert.False(_gate.IsTabEnabled(Timetable));
        Assert.False(_gate.IsTabEnabled(Rooms));
        Assert.True(_gate.IsTabEnabled(MoreTab));
    }

    [Fact]
    public void TrasaLogowania_NaStosieZakladkiBezLogowania()
    {
        Assert.Equal("//more/login", _gate.LoginRoute);
    }

    [Fact]
    public async Task Start_BezSesji_EkranLogowaniaIZakladkiNieaktywne()
    {
        await _gate.InitializeAsync();

        Assert.Equal(new[] { "//more/login" }, _navigation.Routes);
        Assert.False(_gate.IsTabEnabled(Timetable));
        Assert.Equal(1, _changedCount);
    }

    [Fact]
    public async Task Start_ZSesja_BezNawigacjiIZakladkiAktywne()
    {
        await _store.SaveAsync(Session);

        await _gate.InitializeAsync();

        Assert.Empty(_navigation.Routes);
        Assert.True(_gate.IsTabEnabled(Timetable));
        Assert.True(_gate.IsTabEnabled(Rooms));
        Assert.Equal(1, _changedCount);
    }

    [Fact]
    public async Task PowtornyStart_NicNieRobi()
    {
        await _gate.InitializeAsync();
        await _gate.InitializeAsync();

        Assert.Single(_navigation.Routes);
        Assert.Equal(1, _changedCount);
    }

    [Fact]
    public async Task Zalogowanie_ZdejmujeLogowanieIPrzechodziDoPierwszejZakladki()
    {
        await _gate.InitializeAsync();
        _navigation.Routes.Clear();

        await SignInAsync();

        // Pierwsza zakładka według kolejności (Order), nie według kolejności pozycji w module.
        Assert.Equal(new[] { "//more", "//timetable" }, _navigation.Routes);
        Assert.True(_gate.IsTabEnabled(Timetable));
        Assert.Equal(2, _changedCount);
    }

    [Fact]
    public async Task Wylogowanie_EkranLogowaniaIZakladkiNieaktywne()
    {
        await _store.SaveAsync(Session);
        await _gate.InitializeAsync();

        await _auth.SignOutAsync();

        Assert.Equal(new[] { "//more/login" }, _navigation.Routes);
        Assert.False(_gate.IsTabEnabled(Timetable));
    }

    [Fact]
    public async Task Wygasniecie401_EkranLogowaniaIZakladkiNieaktywne()
    {
        await _store.SaveAsync(Session);
        await _gate.InitializeAsync();

        await _auth.HandleUnauthorizedAsync(Session);

        Assert.Equal(new[] { "//more/login" }, _navigation.Routes);
        Assert.False(_gate.IsTabEnabled(Rooms));
    }

    [Fact]
    public async Task BladNawigacji_NieWywracaAplikacji()
    {
        _navigation.GoToError = new InvalidOperationException("Brak Shell.Current.");

        await _gate.InitializeAsync();

        Assert.Single(_navigation.Routes);
        Assert.False(_gate.IsTabEnabled(Timetable));
    }
}
