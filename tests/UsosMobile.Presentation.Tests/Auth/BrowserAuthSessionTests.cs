using UsosMobile.Presentation.Auth;

namespace UsosMobile.Presentation.Tests.Auth;

public class BrowserAuthSessionTests
{
    private static readonly Uri Callback = new("io.github.olimo54323.usosmobile://auth");

    private readonly BrowserAuthSession _session = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Powrot_ParametryZAdresu()
    {
        var result = _session.Begin(Callback, Ct);

        var completed = _session.Complete(
            new Uri("io.github.olimo54323.usosmobile://auth?oauth_token=REQ-TOKEN&oauth_verifier=12%2034"));

        Assert.True(completed);
        var parameters = await result;
        Assert.NotNull(parameters);
        Assert.Equal("REQ-TOKEN", parameters["oauth_token"]);
        Assert.Equal("12 34", parameters["oauth_verifier"]);
        Assert.False(_session.IsWaiting);
    }

    [Fact]
    public async Task Powrot_BezVerifiera_ParametryBezNiego()
    {
        // Komplet parametrów sprawdza SignInCoordinator – tu ważne, że oczekiwanie się kończy.
        var result = _session.Begin(Callback, Ct);

        _session.Complete(new Uri("io.github.olimo54323.usosmobile://auth?oauth_token=REQ-TOKEN"));

        var parameters = await result;
        Assert.NotNull(parameters);
        Assert.False(parameters.ContainsKey("oauth_verifier"));
    }

    [Theory]
    [InlineData("obca.aplikacja://auth?oauth_token=X&oauth_verifier=Y")]
    [InlineData("io.github.olimo54323.usosmobile://inny?oauth_token=X&oauth_verifier=Y")]
    [InlineData("https://auth/?oauth_token=X&oauth_verifier=Y")]
    public void ObcyAdres_Ignorowany(string url)
    {
        var result = _session.Begin(Callback, Ct);

        Assert.False(_session.Complete(new Uri(url)));
        Assert.False(result.IsCompleted);
        Assert.True(_session.IsWaiting);
    }

    [Fact]
    public void AdresBezTrwajacegoLogowania_Ignorowany()
    {
        Assert.False(_session.Complete(new Uri("io.github.olimo54323.usosmobile://auth?oauth_token=X&oauth_verifier=Y")));
    }

    [Fact]
    public async Task PowrotDoAplikacjiBezAdresu_Null()
    {
        var result = _session.Begin(Callback, Ct);

        _session.AppResumed();

        Assert.Null(await result);
        Assert.False(_session.IsWaiting);
    }

    [Fact]
    public async Task PowrotDoAplikacjiPoAdresie_WynikZostaje()
    {
        var result = _session.Begin(Callback, Ct);

        _session.Complete(new Uri("io.github.olimo54323.usosmobile://auth?oauth_token=T&oauth_verifier=V"));
        _session.AppResumed();

        var parameters = await result;
        Assert.NotNull(parameters);
        Assert.Equal("V", parameters["oauth_verifier"]);
    }

    [Fact]
    public async Task DrugieLogowanie_KonczyPierwsze()
    {
        var first = _session.Begin(Callback, Ct);
        var second = _session.Begin(Callback, Ct);

        Assert.Null(await first);
        Assert.False(second.IsCompleted);

        _session.Complete(new Uri("io.github.olimo54323.usosmobile://auth?oauth_token=T&oauth_verifier=V"));

        Assert.NotNull(await second);
    }

    [Fact]
    public async Task Anulowanie_OperationCanceledIKoniecOczekiwania()
    {
        using var cts = new CancellationTokenSource();
        var result = _session.Begin(Callback, cts.Token);

        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result);
        Assert.False(_session.IsWaiting);
    }

    [Fact]
    public async Task Cancel_Null()
    {
        var result = _session.Begin(Callback, Ct);

        _session.Cancel();

        Assert.Null(await result);
    }
}
