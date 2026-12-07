using UsosMobile.Core.Auth;

namespace UsosMobile.Core.Tests.Auth;

public class AuthServiceTests
{
    private static readonly UsosSession StoredSession = new("polsl", new AccessToken("OLD-TOKEN", "OLD-SECRET"));

    private readonly InMemoryTokenStore _store = new();
    private readonly FakeAuthorizationFlow _flow = new();
    private readonly List<AuthStateChangedEventArgs> _events = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private AuthService CreateService()
    {
        var service = new AuthService(_store, _flow);
        service.StateChanged += (_, e) => _events.Add(e);
        return service;
    }

    private async Task<AuthService> SignedInService()
    {
        _store.Stored = StoredSession;
        var service = CreateService();
        await service.InitializeAsync();
        return service;
    }

    [Fact]
    public async Task Initialize_PustyMagazyn_Niezalogowany()
    {
        var service = CreateService();

        await service.InitializeAsync();

        Assert.False(service.IsSignedIn);
        Assert.Null(service.Session);
        Assert.Empty(_events);
    }

    [Fact]
    public async Task Initialize_ZapisanaSesja_Zalogowany()
    {
        var service = await SignedInService();

        Assert.True(service.IsSignedIn);
        Assert.Equal(StoredSession, service.Session);
        Assert.Empty(_events);
    }

    [Fact]
    public async Task Initialize_BladOdczytu_NiezalogowanyIMagazynWyczyszczony()
    {
        _store.Stored = StoredSession;
        _store.ThrowOnLoad = true;
        var service = CreateService();

        await service.InitializeAsync();

        Assert.False(service.IsSignedIn);
        Assert.Equal(1, _store.ClearCount);
        Assert.Null(_store.Stored);
    }

    [Fact]
    public async Task Initialize_BladOdczytuICzyszczenia_NiezalogowanyBezWyjatku()
    {
        _store.ThrowOnLoad = true;
        _store.ThrowOnClear = true;
        var service = CreateService();

        await service.InitializeAsync();

        Assert.False(service.IsSignedIn);
    }

    [Fact]
    public async Task BeginSignIn_PrzekazujeUczelnieIAdresPowrotu()
    {
        var callback = new Uri("usosmobile://auth");

        var request = await CreateService().BeginSignInAsync("polsl", callback, Ct);

        Assert.Equal(("polsl", (Uri?)callback), Assert.Single(_flow.Starts));
        Assert.Equal("REQ-TOKEN", request.RequestToken);
    }

    [Fact]
    public async Task CompleteSignIn_ZapisujeSesjeIZglaszaZdarzenie()
    {
        var service = CreateService();
        await service.InitializeAsync();

        // PIN wklejony ze spacją i znakiem nowej linii.
        var session = await service.CompleteSignInAsync(FakeAuthorizationFlow.Request(), " 1234 \n", cancellationToken: Ct);

        Assert.Equal(new UsosSession("polsl", FakeAuthorizationFlow.IssuedToken), session);
        Assert.Equal("1234", Assert.Single(_flow.Verifiers));
        Assert.True(service.IsSignedIn);
        Assert.Equal(session, _store.Stored);

        var e = Assert.Single(_events);
        Assert.Equal(AuthStateChangeReason.SignedIn, e.Reason);
        Assert.Equal(session, e.Session);
    }

    [Fact]
    public async Task CompleteSignIn_ZgodnyTokenZAdresuPowrotu_Loguje()
    {
        var service = CreateService();

        await service.CompleteSignInAsync(FakeAuthorizationFlow.Request(), "VERIFIER", "REQ-TOKEN", Ct);

        Assert.True(service.IsSignedIn);
    }

    [Fact]
    public async Task Bezpieczenstwo_NiezgodnyTokenZAdresuPowrotu_OdrzuconeINicNieZapisane()
    {
        var service = CreateService();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CompleteSignInAsync(FakeAuthorizationFlow.Request(), "VERIFIER", "CUDZY-TOKEN", Ct));

        Assert.Empty(_flow.Verifiers);
        Assert.Equal(0, _store.SaveCount);
        Assert.False(service.IsSignedIn);
        Assert.Empty(_events);
    }

    [Fact]
    public async Task CompleteSignIn_BladWymiany_NicNieZapisaneBezZdarzenia()
    {
        _flow.CompleteError = new HttpRequestException("Brak sieci");
        var service = CreateService();

        await Assert.ThrowsAsync<HttpRequestException>(
            () => service.CompleteSignInAsync(FakeAuthorizationFlow.Request(), "VERIFIER", cancellationToken: Ct));

        Assert.Equal(0, _store.SaveCount);
        Assert.False(service.IsSignedIn);
        Assert.Empty(_events);
    }

    [Fact]
    public async Task SignOut_CzysciMagazynIZglaszaWylogowanie()
    {
        var service = await SignedInService();

        await service.SignOutAsync();

        Assert.False(service.IsSignedIn);
        Assert.Null(_store.Stored);
        var e = Assert.Single(_events);
        Assert.Equal(AuthStateChangeReason.SignedOut, e.Reason);
        Assert.Null(e.Session);
    }

    [Fact]
    public async Task HandleUnauthorized_BiezacaSesja_CzysciMagazynIZglaszaWygasniecie()
    {
        var service = await SignedInService();

        var handled = await service.HandleUnauthorizedAsync(StoredSession);

        Assert.True(handled);
        Assert.False(service.IsSignedIn);
        Assert.Null(_store.Stored);
        Assert.Equal(AuthStateChangeReason.Expired, Assert.Single(_events).Reason);
    }

    [Fact]
    public async Task HandleUnauthorized_StaraSesja_NieWylogowujeNowej()
    {
        var service = await SignedInService();
        var old = new UsosSession("polsl", new AccessToken("STARY", "STARY-SEKRET"));

        var handled = await service.HandleUnauthorizedAsync(old);

        Assert.False(handled);
        Assert.True(service.IsSignedIn);
        Assert.Equal(StoredSession, _store.Stored);
        Assert.Empty(_events);
    }

    [Fact]
    public async Task HandleUnauthorized_KilkaOdpowiedzi401Naraz_JednoZdarzenie()
    {
        var service = await SignedInService();

        var results = await Task.WhenAll(
            service.HandleUnauthorizedAsync(StoredSession),
            service.HandleUnauthorizedAsync(StoredSession),
            service.HandleUnauthorizedAsync(StoredSession));

        Assert.Single(results, r => r);
        Assert.Single(_events);
        Assert.Equal(1, _store.ClearCount);
    }

    [Fact]
    public async Task HandleUnauthorized_BezSesji_NicNieRobi()
    {
        var service = CreateService();
        await service.InitializeAsync();

        Assert.False(await service.HandleUnauthorizedAsync(StoredSession));
        Assert.Empty(_events);
    }

    [Fact]
    public void Bezpieczenstwo_ToStringNieZawieraTokenowAniSekretow()
    {
        var texts = new[]
        {
            new AccessToken("TOKEN-X", "SEKRET-X").ToString(),
            new UsosSession("polsl", new AccessToken("TOKEN-X", "SEKRET-X")).ToString(),
            new AuthorizationRequest("polsl", "TOKEN-X", "SEKRET-X", new Uri("https://usosapi.polsl.pl/")).ToString(),
        };

        foreach (var text in texts)
        {
            Assert.DoesNotContain("TOKEN-X", text);
            Assert.DoesNotContain("SEKRET-X", text);
        }
    }
}
