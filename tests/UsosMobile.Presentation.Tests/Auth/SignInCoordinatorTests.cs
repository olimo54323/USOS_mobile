using UsosMobile.Core.Auth;
using UsosMobile.Presentation.Auth;

namespace UsosMobile.Presentation.Tests.Auth;

public class SignInCoordinatorTests
{
    private readonly InMemoryTokenStore _store = new();
    private readonly FakeAuthorizationFlow _flow = new();
    private readonly FakeExternalBrowser _browser = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private SignInCoordinator Coordinator() => new(new AuthService(_store, _flow), _browser);

    private static Dictionary<string, string> Callback(string? token, string? verifier)
    {
        var parameters = new Dictionary<string, string>();
        if (token is not null)
        {
            parameters["oauth_token"] = token;
        }

        if (verifier is not null)
        {
            parameters["oauth_verifier"] = verifier;
        }

        return parameters;
    }

    [Fact]
    public void AdresPowrotu_SchematIHostZgodneZeStalymi()
    {
        Assert.Equal(AuthCallback.Scheme, AuthCallback.Url.Scheme);
        Assert.Equal(AuthCallback.Host, AuthCallback.Url.Host);
    }

    [Fact]
    public async Task Przegladarka_PowrotZVerifierem_ZalogowanoISesjaZapisana()
    {
        _browser.CallbackParameters = Callback("REQ-TOKEN", "VERIFIER");

        var result = await Coordinator().SignInWithBrowserAsync("polsl", Ct);

        Assert.Equal(SignInStatus.Success, result.Status);
        Assert.Equal(new UsosSession("polsl", FakeAuthorizationFlow.IssuedToken), result.Session);
        Assert.Equal(result.Session, _store.Stored);
        Assert.Equal("VERIFIER", Assert.Single(_flow.Verifiers));
    }

    [Fact]
    public async Task Przegladarka_DostajeStroneZgodyIAdresPowrotu()
    {
        _browser.CallbackParameters = Callback("REQ-TOKEN", "VERIFIER");

        await Coordinator().SignInWithBrowserAsync("polsl", Ct);

        Assert.Equal(("polsl", (Uri?)AuthCallback.Url), Assert.Single(_flow.Starts));
        Assert.Equal((FakeAuthorizationFlow.AuthorizeUrl, AuthCallback.Url), Assert.Single(_browser.Authentications));
    }

    [Fact]
    public async Task Przegladarka_UzytkownikZamknal_AnulowanoBezZapisu()
    {
        _browser.CallbackParameters = null;

        var result = await Coordinator().SignInWithBrowserAsync("polsl", Ct);

        Assert.Equal(SignInStatus.Cancelled, result.Status);
        Assert.Null(result.Error);
        Assert.Empty(_flow.Verifiers);
        Assert.Null(_store.Stored);
    }

    [Theory]
    [InlineData("REQ-TOKEN", null)]
    [InlineData("REQ-TOKEN", " ")]
    [InlineData(null, "VERIFIER")]
    [InlineData("CUDZY-TOKEN", "VERIFIER")]
    public async Task Bezpieczenstwo_NiepoprawnyPowrot_BladBezZapisu(string? token, string? verifier)
    {
        _browser.CallbackParameters = Callback(token, verifier);

        var result = await Coordinator().SignInWithBrowserAsync("polsl", Ct);

        Assert.Equal(SignInStatus.Failed, result.Status);
        Assert.NotNull(result.Error);
        Assert.Empty(_flow.Verifiers);
        Assert.Null(_store.Stored);
    }

    [Fact]
    public async Task Przegladarka_BladUsos_BladBezOtwieraniaPrzegladarki()
    {
        var error = new HttpRequestException("Brak sieci");
        _flow.StartError = error;

        var result = await Coordinator().SignInWithBrowserAsync("polsl", Ct);

        Assert.Equal(SignInStatus.Failed, result.Status);
        Assert.Same(error, result.Error);
        Assert.Empty(_browser.Authentications);
    }

    [Fact]
    public async Task Pin_Start_BezAdresuPowrotuIOtwartaStronaZgody()
    {
        var request = await Coordinator().BeginPinSignInAsync("polsl", Ct);

        Assert.Equal(("polsl", (Uri?)null), Assert.Single(_flow.Starts));
        Assert.Equal(FakeAuthorizationFlow.AuthorizeUrl, Assert.Single(_browser.Opened));
        Assert.Equal("REQ-TOKEN", request.RequestToken);
    }

    [Fact]
    public async Task Pin_Zakonczenie_ZalogowanoZPinemBezSpacji()
    {
        var coordinator = Coordinator();
        var request = await coordinator.BeginPinSignInAsync("polsl", Ct);

        var result = await coordinator.CompletePinSignInAsync(request, " 12345678 ", Ct);

        Assert.Equal(SignInStatus.Success, result.Status);
        Assert.Equal("12345678", Assert.Single(_flow.Verifiers));
        Assert.NotNull(_store.Stored);
    }

    [Fact]
    public async Task Pin_BladUsos_BladBezZapisu()
    {
        var coordinator = Coordinator();
        var request = await coordinator.BeginPinSignInAsync("polsl", Ct);
        _flow.CompleteError = new InvalidOperationException("Zły PIN");

        var result = await coordinator.CompletePinSignInAsync(request, "0000", Ct);

        Assert.Equal(SignInStatus.Failed, result.Status);
        Assert.Null(_store.Stored);
    }

    [Fact]
    public async Task Pin_Pusty_BladBezZapytania()
    {
        var coordinator = Coordinator();
        var request = await coordinator.BeginPinSignInAsync("polsl", Ct);

        var result = await coordinator.CompletePinSignInAsync(request, "  ", Ct);

        Assert.Equal(SignInStatus.Failed, result.Status);
        Assert.IsAssignableFrom<ArgumentException>(result.Error);
        Assert.Empty(_flow.Verifiers);
    }
}
