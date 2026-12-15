using System.Net;
using System.Text;
using UsosMobile.Api.Auth;
using UsosMobile.Api.Client;
using UsosMobile.Api.Configuration;
using UsosMobile.Api.Data;
using UsosMobile.Api.OAuth;
using UsosMobile.Api.Tests.Client;
using UsosMobile.Api.Tests.OAuth;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Documents;
using UsosMobile.Core.Usos;

namespace UsosMobile.Api.Tests.Data;

// Dokumenty administracyjne (adm_documents/*, blobbox/get) na przykładowych odpowiedziach, bez sieci.
// Fixtures mają pola według apiref, wartości są zmyślone (formaty dat i postać „actions” niezweryfikowane).
public class UsosDocumentsTests
{
    private static readonly UsosUniversity Polsl =
        new("polsl", "Politechnika Śląska w Gliwicach", new Uri("https://usosapi.polsl.pl/"), "KLUCZ", "SEKRET");

    private const string DocumentFields = "id|published_date|delivered_date|id_blobbox|actions|name|status|type|type_name";

    private readonly SessionStore _store = new();
    private readonly AuthService _auth;

    public UsosDocumentsTests()
    {
        _auth = new AuthService(_store, new NoSignInFlow());
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private UsosDataSource DataSource(FakeHttpMessageHandler handler) =>
        new(
            UsosConfiguration.Valid(new UsosOptions([Polsl], Polsl)),
            _auth,
            new FakeHttpClientFactory(handler),
            new OAuthSigner(FixedTimeProvider.FromUnixSeconds(1_700_000_000), () => "staly-nonce"),
            new UsosRequestLimiter());

    private async Task SignInAsync()
    {
        await _store.SaveAsync(new UsosSession("polsl", new AccessToken("ACC-TOKEN", "ACC-SECRET")));
        await _auth.InitializeAsync();
    }

    private static Dictionary<string, string> ParseForm(string body) =>
        body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(p => PercentEncoding.DecodeForm(p[0]), p => PercentEncoding.DecodeForm(p.Length > 1 ? p[1] : ""));

    [Fact]
    public void Logowanie_ProsiOScopeDokumentow()
    {
        Assert.Contains("adm_documents", UsosAuthenticator.Scopes.Split('|'));
    }

    [Fact]
    public async Task Lista_ZapytanieZTokenemSesjiIPolami()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, "[]");

        var documents = await DataSource(handler).GetUserDocumentsAsync(Ct);

        Assert.Empty(documents);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/adm_documents/user_documents"), request.Url);
        Assert.Equal(new Dictionary<string, string> { ["fields"] = DocumentFields }, ParseForm(request.Body));
        Assert.Contains("oauth_token=\"ACC-TOKEN\"", request.Authorization);
    }

    [Fact]
    public async Task Lista_MapowanieZFixture()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("adm_documents_user_documents.json"));

        var documents = await DataSource(handler).GetUserDocumentsAsync(Ct);

        // Czwarty dokument nie ma identyfikatora – pominięty.
        Assert.Equal(new[] { "1001", "1002", "1003" }, documents.Select(d => d.Id));

        var toReceive = documents[0];
        Assert.Equal(new LocalizedText("Decyzja w sprawie stypendium", "Scholarship decision"), toReceive.Name);
        Assert.Equal(AdmDocumentType.D, toReceive.Type);
        Assert.Equal(new LocalizedText("Decyzja", "Decision"), toReceive.TypeName);
        Assert.Equal(new LocalizedText("Do odbioru", "To be received"), toReceive.Status);
        Assert.Equal(AdmDocumentActions.ReceiveDocument, toReceive.Actions);
        Assert.True(toReceive.Allows(AdmDocumentActions.ReceiveDocument));
        Assert.False(toReceive.Allows(AdmDocumentActions.GetUpo));
        Assert.Equal(new DateTime(2026, 12, 10, 9, 15, 0), toReceive.PublishedAt);
        Assert.Null(toReceive.DeliveredAt);
        Assert.Equal("5001", toReceive.BlobId);

        // Identyfikatory liczbowe, mała litera typu, kilka czynności naraz.
        var received = documents[1];
        Assert.Equal(AdmDocumentType.P, received.Type);
        Assert.Equal(AdmDocumentActions.GetDocument | AdmDocumentActions.GetUpo | AdmDocumentActions.GetUpd, received.Actions);
        Assert.Equal(new DateTime(2026, 11, 3, 8, 30, 12), received.DeliveredAt);
        Assert.Equal("5002", received.BlobId);
        Assert.Equal("Postanowienie", received.Name.Get("en"));

        // Nieznany typ i czynność, nieczytelna data, brak nazwy i pliku – bez błędu.
        var unusual = documents[2];
        Assert.Equal(AdmDocumentType.Unknown, unusual.Type);
        Assert.Equal(AdmDocumentActions.GetDocument, unusual.Actions);
        Assert.Null(unusual.PublishedAt);
        Assert.Null(unusual.DeliveredAt);
        Assert.Null(unusual.BlobId);
        Assert.Null(unusual.Status);
        Assert.Equal(new LocalizedText("1003", "1003"), unusual.Name);
    }

    [Theory]
    [InlineData("""["GET_UPO","GET_UPD"]""")]
    [InlineData("""{"GET_UPO":true,"GET_UPD":{"url":"x"},"RECEIVE_DOCUMENT":false,"GET_DOCUMENT":null}""")]
    [InlineData("\"GET_UPO|GET_UPD\"")]
    public async Task Lista_AkcjeWRoznychPostaciach(string actions)
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, $$"""[{"id":"1","actions":{{actions}}}]""");

        var document = Assert.Single(await DataSource(handler).GetUserDocumentsAsync(Ct));

        Assert.Equal(AdmDocumentActions.GetUpo | AdmDocumentActions.GetUpd, document.Actions);
    }

    [Theory]
    [InlineData("2026-12-10 09:15:00", 9, 15)]
    [InlineData("2026-12-10 09:15", 9, 15)]
    [InlineData("2026-12-10T09:15:00", 9, 15)]
    [InlineData("2026-12-10", 0, 0)]
    public async Task Lista_FormatyDat(string date, int hour, int minute)
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, $$"""[{"id":"1","published_date":"{{date}}"}]""");

        var document = Assert.Single(await DataSource(handler).GetUserDocumentsAsync(Ct));

        Assert.Equal(new DateTime(2026, 12, 10, hour, minute, 0), document.PublishedAt);
    }

    [Fact]
    public async Task Lista_401_KonczySesje()
    {
        // Zachowanie sprzed rozróżnienia braku scope (E5.2): każde 401 z metody z tokenem kończy sesję.
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.Unauthorized, Fixture("error_401.json"));

        var error = await Assert.ThrowsAsync<UsosApiException>(() => DataSource(handler).GetUserDocumentsAsync(Ct));

        Assert.Equal(UsosErrorKind.Unauthorized, error.Kind);
        Assert.False(_auth.IsSignedIn);
    }

    [Fact]
    public async Task Lista_403_SesjaZostaje()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.Forbidden, """{"message":"Brak uprawnień.","error":"forbidden"}""");

        var error = await Assert.ThrowsAsync<UsosApiException>(() => DataSource(handler).GetUserDocumentsAsync(Ct));

        Assert.Equal(UsosErrorKind.Forbidden, error.Kind);
        Assert.True(_auth.IsSignedIn);
    }

    [Fact]
    public async Task Lista_BezSesji_InvalidOperationBezZapytania()
    {
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, "[]");

        await Assert.ThrowsAsync<InvalidOperationException>(() => DataSource(handler).GetUserDocumentsAsync(Ct));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Dokument_ParametryIMapowanie()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("adm_documents_document.json"));

        var document = await DataSource(handler).GetDocumentAsync("1001", Ct);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/adm_documents/document"), request.Url);
        Assert.Equal(new Dictionary<string, string> { ["id"] = "1001", ["fields"] = DocumentFields }, ParseForm(request.Body));
        Assert.Equal("1001", document.Id);
        Assert.Equal(new DateTime(2026, 12, 13, 14, 5, 0), document.DeliveredAt);
        Assert.Equal(AdmDocumentActions.GetDocument | AdmDocumentActions.GetUpd, document.Actions);
    }

    [Fact]
    public async Task Dokument_BezIdentyfikatora_InvalidResponse()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, """{"id":null,"name":{"pl":"X","en":"X"}}""");

        var error = await Assert.ThrowsAsync<UsosApiException>(() => DataSource(handler).GetDocumentAsync("1001", Ct));

        Assert.Equal(UsosErrorKind.InvalidResponse, error.Kind);
    }

    [Theory]
    [InlineData("pl", "pl")]
    [InlineData("en", "en")]
    [InlineData("de", "pl")]
    public async Task Kod_ParametryIOdpowiedz(string language, string expectedLang)
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("adm_documents_generate_code.json"));

        var info = await DataSource(handler).SendReceiveCodeAsync("1001", language, Ct);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/adm_documents/generate_code"), request.Url);
        Assert.Equal(new Dictionary<string, string> { ["id"] = "1001", ["lang"] = expectedLang }, ParseForm(request.Body));
        Assert.Equal("jan.kowalski@student.polsl.pl", info.Email);
        Assert.Equal(new DateTime(2026, 12, 13, 14, 0, 0), info.SentAt);
    }

    [Fact]
    public async Task Odbior_PustyObiekt_Sukces()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, "{}");

        var result = await DataSource(handler).ReceiveDocumentAsync("1001", " 123456 ", Ct);

        Assert.True(result.Succeeded);
        Assert.Null(result.Message);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/adm_documents/receive"), request.Url);
        Assert.Equal(new Dictionary<string, string> { ["id"] = "1001", ["code"] = "123456" }, ParseForm(request.Body));
    }

    [Fact]
    public async Task Odbior_Err_KomunikatZLangDict()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("adm_documents_receive_err.json"));

        var result = await DataSource(handler).ReceiveDocumentAsync("1001", "000000", Ct);

        Assert.False(result.Succeeded);
        Assert.Equal(
            new LocalizedText("Niepoprawny kod. Pozostały 2 próby.", "Invalid code. 2 attempts left."),
            result.Message);
        Assert.True(_auth.IsSignedIn);
    }

    [Theory]
    [InlineData("""{"status":"Err","message":"Kod wygasł."}""", "Kod wygasł.")]
    [InlineData("""{"status":"err"}""", null)]
    public async Task Odbior_ErrInnePostaci(string json, string? expectedMessage)
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, json);

        var result = await DataSource(handler).ReceiveDocumentAsync("1001", "1", Ct);

        Assert.False(result.Succeeded);
        Assert.Equal(expectedMessage, result.Message?.Pl);
    }

    [Fact]
    public async Task Odbior_NieznanyStatus_InvalidResponse()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, """{"status":"Pending"}""");

        var error = await Assert.ThrowsAsync<UsosApiException>(() => DataSource(handler).ReceiveDocumentAsync("1001", "1", Ct));

        Assert.Equal(UsosErrorKind.InvalidResponse, error.Kind);
    }

    [Fact]
    public async Task Odbior_PustyKod_BezZapytania()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, "{}");

        await Assert.ThrowsAsync<ArgumentException>(() => DataSource(handler).ReceiveDocumentAsync("1001", "  ", Ct));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Plik_PodpisSamymKluczemKonsumenta()
    {
        await SignInAsync();
        byte[] pdf = [0x25, 0x50, 0x44, 0x46, 0x2D];
        var handler = FakeHttpMessageHandler.ReturningBytes(HttpStatusCode.OK, pdf, "application/pdf", "decyzja.pdf");

        var file = await DataSource(handler).GetDocumentFileAsync("5001", Ct);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/blobbox/get"), request.Url);
        Assert.Equal(new Dictionary<string, string> { ["blob_id"] = "5001" }, ParseForm(request.Body));
        Assert.Contains("oauth_consumer_key=\"KLUCZ\"", request.Authorization);
        Assert.DoesNotContain("oauth_token", request.Authorization);
        Assert.Equal(pdf, file.Content);
        Assert.Equal("application/pdf", file.MediaType);
        Assert.Equal("decyzja.pdf", file.FileName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("application/octet-stream")]
    public async Task Plik_BezTypu_PdfINazwaDomyslna(string? mediaType)
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.ReturningBytes(HttpStatusCode.OK, [1, 2], mediaType);

        var file = await DataSource(handler).GetDocumentFileAsync("5001", Ct);

        Assert.Equal("application/pdf", file.MediaType);
        Assert.Equal("dokument_5001.pdf", file.FileName);
    }

    [Fact]
    public async Task Plik_InnyTyp_RozszerzenieZTypu()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.ReturningBytes(HttpStatusCode.OK, [1], "image/png");

        var file = await DataSource(handler).GetDocumentFileAsync("5001", Ct);

        Assert.Equal("image/png", file.MediaType);
        Assert.Equal("dokument_5001.png", file.FileName);
    }

    [Theory]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("..\\pismo.pdf", "pismo.pdf")]
    [InlineData("a:b?.pdf", "a_b_.pdf")]
    [InlineData("..", "dokument_5001.pdf")]
    public async Task Plik_NazwaZSerwera_Oczyszczona(string headerName, string expected)
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.ReturningBytes(HttpStatusCode.OK, [1], "application/pdf", headerName);

        var file = await DataSource(handler).GetDocumentFileAsync("5001", Ct);

        Assert.Equal(expected, file.FileName);
    }

    [Fact]
    public async Task Plik_401_SesjaZostaje()
    {
        // Zapytanie bez tokenu: 401 dotyczy klucza albo pliku, nie sesji użytkownika.
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.Unauthorized, Fixture("error_401.json"));

        var error = await Assert.ThrowsAsync<UsosApiException>(() => DataSource(handler).GetDocumentFileAsync("5001", Ct));

        Assert.Equal(UsosErrorKind.Unauthorized, error.Kind);
        Assert.True(_auth.IsSignedIn);
    }

    [Fact]
    public async Task Plik_BezSesji_InvalidOperationBezZapytania()
    {
        var handler = FakeHttpMessageHandler.ReturningBytes(HttpStatusCode.OK, [1], "application/pdf");

        await Assert.ThrowsAsync<InvalidOperationException>(() => DataSource(handler).GetDocumentFileAsync("5001", Ct));

        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(true, "adm_documents/get_upo", "upo_1002.xml")]
    [InlineData(false, "adm_documents/get_upd", "upd_1002.xml")]
    public async Task Poswiadczenie_ParametrIXml(bool upo, string method, string fileName)
    {
        await SignInAsync();
        var xml = Encoding.UTF8.GetBytes("""<?xml version="1.0" encoding="UTF-8"?><pos:Dokument xmlns:pos="http://crd.gov.pl/xml/schematy/UPO/2008/05/09/"/>""");
        var handler = FakeHttpMessageHandler.ReturningBytes(HttpStatusCode.OK, xml, "text/plain");

        var source = DataSource(handler);
        var file = upo ? await source.GetUpoAsync("1002", Ct) : await source.GetUpdAsync("1002", Ct);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/" + method), request.Url);
        Assert.Equal(new Dictionary<string, string> { ["adm_document_id"] = "1002" }, ParseForm(request.Body));
        Assert.Contains("oauth_token=\"ACC-TOKEN\"", request.Authorization);
        Assert.Equal(xml, file.Content);
        Assert.Equal("application/xml", file.MediaType);
        Assert.Equal(fileName, file.FileName);
    }

    [Fact]
    public async Task Poswiadczenie_400_BadRequestSesjaZostaje()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.BadRequest, """{"message":"Brak UPO.","error":"object_not_found"}""");

        var error = await Assert.ThrowsAsync<UsosApiException>(() => DataSource(handler).GetUpoAsync("1002", Ct));

        Assert.Equal(UsosErrorKind.BadRequest, error.Kind);
        Assert.Equal("object_not_found", error.UsosError);
        Assert.True(_auth.IsSignedIn);
    }

    [Fact]
    public async Task Poswiadczenie_401_KonczySesje()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.Unauthorized, Fixture("error_401.json"));

        await Assert.ThrowsAsync<UsosApiException>(() => DataSource(handler).GetUpdAsync("1002", Ct));

        Assert.False(_auth.IsSignedIn);
    }

    // Magazyn sesji w pamięci (wzorzec z UsosDataSourceTests).
    private sealed class SessionStore : ITokenStore
    {
        public UsosSession? Stored { get; set; }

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

    private sealed class NoSignInFlow : IUsosAuthorizationFlow
    {
        public Task<AuthorizationRequest> StartAsync(string universityId, Uri? callbackUrl, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Test nie loguje się.");

        public Task<AccessToken> CompleteAsync(AuthorizationRequest request, string verifier, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Test nie loguje się.");
    }
}
