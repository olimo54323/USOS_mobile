using System.Net;
using Microsoft.Extensions.DependencyInjection;
using UsosMobile.Api.Auth;
using UsosMobile.Api.Client;
using UsosMobile.Api.Configuration;
using UsosMobile.Api.Data;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Usos;
using UsosMobile.Api.OAuth;
using UsosMobile.Api.Tests.OAuth;

namespace UsosMobile.Api.Tests.Client;

public class UsosClientTests
{
    private static readonly Uri BaseUrl = new("https://usosapi.polsl.pl/");
    private const string Method = "users/user";

    private static readonly KeyValuePair<string, string>[] Arguments =
    [
        new("fields", "id|first_name|last_name|student_number"),
    ];

    private static readonly OAuthCredentials Credentials =
        new("KLUCZ-KONSUMENTA", "SEKRET-KONSUMENTA", "TOKEN-UZYTKOWNIKA", "SEKRET-TOKENU");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    // Stały czas i nonce: podpis da się policzyć w teście niezależnie.
    private static OAuthSigner FixedSigner() =>
        new(FixedTimeProvider.FromUnixSeconds(1_700_000_000), () => "staly-nonce");

    private static UsosClient Client(HttpMessageHandler handler, UsosRequestLimiter? limiter = null, TimeSpan? timeout = null)
    {
        var http = new HttpClient(handler);
        if (timeout is not null)
        {
            http.Timeout = timeout.Value;
        }

        return new UsosClient(http, FixedSigner(), limiter ?? new UsosRequestLimiter());
    }

    private static Task<TestUser> CallUser(UsosClient client, Uri? baseUrl = null, CancellationToken? cancellationToken = null) =>
        client.CallAsync(baseUrl ?? BaseUrl, Method, Arguments, Credentials, TestJsonContext.Default.TestUser, cancellationToken ?? Ct);

    private static Dictionary<string, string> ParseForm(string body) =>
        body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(p => PercentEncoding.DecodeForm(p[0]), p => PercentEncoding.DecodeForm(p.Length > 1 ? p[1] : ""));

    [Fact]
    public async Task Zapytanie_PostNaAdresMetodyZParametramiWCieleFormularza()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("users_user.json"));

        await CallUser(Client(handler));

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/users/user"), request.Url);
        Assert.Equal("application/x-www-form-urlencoded", request.ContentType);
        Assert.Equal("id|first_name|last_name|student_number", Assert.Single(ParseForm(request.Body)).Value);
    }

    [Fact]
    public async Task Zapytanie_NaglowekAuthorizationZPodpisemDlaTychSamychParametrow()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("users_user.json"));

        await CallUser(Client(handler));

        var expected = OAuthSigner.ToAuthorizationHeader(FixedSigner().CreateOAuthParameters(
            "POST", new Uri("https://usosapi.polsl.pl/services/users/user"), Arguments, Credentials));
        var authorization = Assert.Single(handler.Requests).Authorization;
        Assert.Equal(expected, authorization);
        Assert.Contains("oauth_token=\"TOKEN-UZYTKOWNIKA\"", authorization);
    }

    [Fact]
    public async Task Sukces_OdczytujeJsonZNazwamiUsos()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("users_user.json"));

        var user = await CallUser(Client(handler));

        Assert.Equal(new TestUser("123456", "Jan", "Kowalski", "300001"), user);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, UsosErrorKind.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, UsosErrorKind.Forbidden)]
    [InlineData(HttpStatusCode.BadRequest, UsosErrorKind.BadRequest)]
    [InlineData(HttpStatusCode.NotFound, UsosErrorKind.BadRequest)]
    [InlineData(HttpStatusCode.TooManyRequests, UsosErrorKind.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, UsosErrorKind.Server)]
    [InlineData(HttpStatusCode.ServiceUnavailable, UsosErrorKind.Server)]
    public async Task BladHttp_DajeWlasciwyRodzajIOpisZUsos(HttpStatusCode status, UsosErrorKind kind)
    {
        var handler = FakeHttpMessageHandler.Returning(status, Fixture("error_400.json"));

        var ex = await Assert.ThrowsAsync<UsosApiException>(() => CallUser(Client(handler)));

        Assert.Equal(kind, ex.Kind);
        Assert.Equal(status, ex.StatusCode);
        Assert.Equal(Method, ex.Method);
        Assert.Equal("Required parameter 'fields' is missing.", ex.UsosMessage);
        Assert.Equal("param_missing", ex.UsosError);
    }

    [Fact]
    public async Task Blad401_KomunikatZawieraOpisZUsos()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.Unauthorized, Fixture("error_401.json"));

        var ex = await Assert.ThrowsAsync<UsosApiException>(() => CallUser(Client(handler)));

        Assert.Equal(UsosErrorKind.Unauthorized, ex.Kind);
        Assert.Equal("invalid_token", ex.UsosError);
        Assert.Contains("users/user", ex.Message);
        Assert.Contains("HTTP 401", ex.Message);
        Assert.Contains("Invalid access token", ex.Message);
    }

    [Fact]
    public async Task BladZTresciaHtml_TylkoKodHttp()
    {
        var handler = FakeHttpMessageHandler.Returning(
            HttpStatusCode.BadGateway, "<html><body>502 Bad Gateway</body></html>", "text/html");

        var ex = await Assert.ThrowsAsync<UsosApiException>(() => CallUser(Client(handler)));

        Assert.Equal(UsosErrorKind.Server, ex.Kind);
        Assert.Equal(HttpStatusCode.BadGateway, ex.StatusCode);
        Assert.Null(ex.UsosMessage);
        Assert.Null(ex.UsosError);
    }

    [Theory]
    [InlineData("{ to nie jest json")]
    [InlineData("null")]
    [InlineData("[]")]
    public async Task NieczytelnaOdpowiedz_DajeInvalidResponse(string body)
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<UsosApiException>(() => CallUser(Client(handler)));

        Assert.Equal(UsosErrorKind.InvalidResponse, ex.Kind);
    }

    [Fact]
    public async Task BladSieci_DajeNetwork()
    {
        var handler = new FakeHttpMessageHandler((_, _) => throw new HttpRequestException("Brak sieci"));

        var ex = await Assert.ThrowsAsync<UsosApiException>(() => CallUser(Client(handler)));

        Assert.Equal(UsosErrorKind.Network, ex.Kind);
        Assert.Null(ex.StatusCode);
        Assert.IsType<HttpRequestException>(ex.InnerException);
    }

    [Fact]
    public async Task PrzekroczonyCzas_DajeNetwork()
    {
        var handler = new FakeHttpMessageHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return FakeHttpMessageHandler.Response(HttpStatusCode.OK, "{}");
        });

        var ex = await Assert.ThrowsAsync<UsosApiException>(
            () => CallUser(Client(handler, timeout: TimeSpan.FromMilliseconds(100))));

        Assert.Equal(UsosErrorKind.Network, ex.Kind);
    }

    [Fact]
    public async Task AnulowaniePrzezWywolujacego_ToOperationCanceledException()
    {
        var handler = new FakeHttpMessageHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return FakeHttpMessageHandler.Response(HttpStatusCode.OK, "{}");
        });
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        cts.CancelAfter(TimeSpan.FromMilliseconds(100));

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CallUser(Client(handler), cancellationToken: cts.Token));

        Assert.IsNotType<UsosApiException>(ex);
    }

    [Fact]
    public async Task Bezpieczenstwo_AdresHttp_OdrzuconyBezWysylania()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("users_user.json"));

        await Assert.ThrowsAsync<ArgumentException>(
            () => CallUser(Client(handler), new Uri("http://usosapi.polsl.pl/")));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Bezpieczenstwo_WyjatekNieZawieraTokenuSekretowAniNaglowka()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.Unauthorized, Fixture("error_401.json"));

        var ex = await Assert.ThrowsAsync<UsosApiException>(() => CallUser(Client(handler)));

        foreach (var text in new[] { ex.Message, ex.ToString() })
        {
            Assert.DoesNotContain("TOKEN-UZYTKOWNIKA", text);
            Assert.DoesNotContain("SEKRET-TOKENU", text);
            Assert.DoesNotContain("SEKRET-KONSUMENTA", text);
            Assert.DoesNotContain("KLUCZ-KONSUMENTA", text);
            Assert.DoesNotContain("oauth_", text);
        }
    }

    [Fact]
    public async Task Limit_NieWiecejZapytanNarazNizUstawiono()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sync = new Lock();
        var current = 0;
        var max = 0;
        var userJson = Fixture("users_user.json");

        var handler = new FakeHttpMessageHandler(async (_, ct) =>
        {
            lock (sync)
            {
                current++;
                max = Math.Max(max, current);
            }

            await gate.Task.WaitAsync(ct);

            lock (sync)
            {
                current--;
            }

            return FakeHttpMessageHandler.Response(HttpStatusCode.OK, userJson);
        });
        var client = Client(handler, new UsosRequestLimiter(2));

        var calls = Enumerable.Range(0, 5).Select(_ => CallUser(client)).ToList();

        // Czekamy, aż dwa zapytania dotrą do serwera, i dajemy chwilę na ewentualne trzecie.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (Volatile.Read(ref current) < 2 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10, Ct);
        }

        await Task.Delay(200, Ct);
        Assert.Equal(2, Volatile.Read(ref current));

        gate.SetResult();
        await Task.WhenAll(calls);

        Assert.Equal(2, max);
        Assert.Equal(5, handler.Requests.Count);
    }

    [Fact]
    public async Task Limit_ZwalnianyPoBledzie()
    {
        var responses = new Queue<HttpResponseMessage>(
        [
            FakeHttpMessageHandler.Response(HttpStatusCode.InternalServerError, "{}"),
            FakeHttpMessageHandler.Response(HttpStatusCode.OK, Fixture("users_user.json")),
        ]);
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(responses.Dequeue()));
        var client = Client(handler, new UsosRequestLimiter(1));

        await Assert.ThrowsAsync<UsosApiException>(() => CallUser(client));
        var user = await CallUser(client).WaitAsync(TimeSpan.FromSeconds(5), Ct);

        Assert.Equal("Jan", user.FirstName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Limit_MusiBycDodatni(int max)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new UsosRequestLimiter(max));
    }

    [Fact]
    public void AddUsosApi_KlientDostepnyZKontenera_LimitWspolny()
    {
        using var provider = new ServiceCollection()
            .AddSingleton(UsosConfiguration.Invalid(["brak pliku sekretów"]))
            .AddSingleton<ITokenStore, EmptyTokenStore>()
            .AddSingleton<AuthService>()
            .AddUsosApi()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        var client = provider.GetRequiredService<UsosClient>();

        Assert.NotNull(client);
        Assert.IsType<UsosAuthenticator>(provider.GetRequiredService<IUsosAuthorizationFlow>());
        Assert.False(provider.GetRequiredService<IUniversityDirectory>().IsConfigured);
        Assert.Same(provider.GetRequiredService<UsosRequestLimiter>(), provider.GetRequiredService<UsosRequestLimiter>());
        Assert.IsType<UsosDataSource>(provider.GetRequiredService<IUsosDataSource>());
        Assert.Same(provider.GetRequiredService<IUsosDataSource>(), provider.GetRequiredService<UsosMobile.Core.Places.IUsosPlacesSource>());
        Assert.Same(provider.GetRequiredService<IUsosDataSource>(), provider.GetRequiredService<UsosMobile.Core.Documents.IUsosDocumentsSource>());
    }

    [Fact]
    public async Task Surowa_BajtyTypINazwaPlikuZNaglowkow()
    {
        byte[] pdf = [0x25, 0x50, 0x44, 0x46, 0x00, 0xFF];
        var handler = FakeHttpMessageHandler.ReturningBytes(HttpStatusCode.OK, pdf, "application/pdf", "pismo.pdf");

        var response = await Client(handler).CallRawAsync(BaseUrl, "blobbox/get", [new("blob_id", "77")], Credentials, Ct);

        Assert.Equal(pdf, response.Content);
        Assert.Equal("application/pdf", response.MediaType);
        Assert.Equal("pismo.pdf", response.FileName);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/blobbox/get"), request.Url);
        Assert.Equal("blob_id=77", request.Body);
    }

    [Fact]
    public async Task Surowa_BezNaglowkow_NullTypINazwa()
    {
        var handler = FakeHttpMessageHandler.ReturningBytes(HttpStatusCode.OK, [1, 2, 3], mediaType: null);

        var response = await Client(handler).CallRawAsync(BaseUrl, "blobbox/get", [], Credentials, Ct);

        Assert.Equal(new byte[] { 1, 2, 3 }, response.Content);
        Assert.Null(response.MediaType);
        Assert.Null(response.FileName);
    }

    [Fact]
    public async Task Surowa_BladHttp_OpisUsosZJson()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.BadRequest, Fixture("error_400.json"));

        var ex = await Assert.ThrowsAsync<UsosApiException>(
            () => Client(handler).CallRawAsync(BaseUrl, "adm_documents/get_upo", [new("adm_document_id", "1")], Credentials, Ct));

        Assert.Equal(UsosErrorKind.BadRequest, ex.Kind);
        Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode);
        Assert.NotNull(ex.UsosMessage);
    }

    // Magazyn sesji do testu kontenera (w aplikacji: SecretTokenStore na SecureStorage).
    private sealed class EmptyTokenStore : ITokenStore
    {
        public Task<UsosSession?> LoadAsync() => Task.FromResult<UsosSession?>(null);

        public Task SaveAsync(UsosSession session) => Task.CompletedTask;

        public Task ClearAsync() => Task.CompletedTask;
    }
}
