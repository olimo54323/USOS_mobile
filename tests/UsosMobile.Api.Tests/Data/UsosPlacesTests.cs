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

// Przedmioty osoby (courses/user), katalog sal (fac, geo) i link subskrypcji (tt/upcoming_share)
// na przykładowych odpowiedziach, bez sieci.
public class UsosPlacesTests
{
    private static readonly UsosUniversity Polsl =
        new("polsl", "Politechnika Śląska w Gliwicach", new Uri("https://usosapi.polsl.pl/"), "KLUCZ", "SEKRET");

    private readonly SessionStore _store = new();
    private readonly AuthService _auth;

    public UsosPlacesTests()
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

    private async Task SignInAsync(string university = "polsl")
    {
        await _store.SaveAsync(new UsosSession(university, new AccessToken("ACC-TOKEN", "ACC-SECRET")));
        await _auth.InitializeAsync();
    }

    // Odpowiedzi według metody (ścieżki); nieznana metoda – 404.
    private static FakeHttpMessageHandler Routes(Dictionary<string, Func<string, string>> responses) =>
        new((request, _) =>
        {
            var method = request.RequestUri!.AbsolutePath["/services/".Length..];
            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Task.FromResult(responses.TryGetValue(method, out var respond)
                ? FakeHttpMessageHandler.Response(HttpStatusCode.OK, respond(body))
                : FakeHttpMessageHandler.Response(HttpStatusCode.NotFound, """{"message": "Not found."}"""));
        });

    private static string Form(string body, string name) =>
        body.Split('&')
            .Select(pair => pair.Split('=', 2))
            .Where(parts => parts.Length == 2 && parts[0] == name)
            .Select(parts => Uri.UnescapeDataString(parts[1]))
            .Single();

    [Fact]
    public async Task Przedmioty_ZapytanieIMapowanie_BezPowtorzen()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("courses_user.json"));

        var courses = await DataSource(handler).GetUserCoursesAsync(Ct);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/courses/user"), request.Url);
        Assert.Equal("active_terms_only=true&fields=" + Uri.EscapeDataString("course_editions[course_id|course_name|term_id]"), request.Body);
        Assert.Contains("oauth_token=\"ACC-TOKEN\"", request.Authorization);

        Assert.Equal(new[] { "RIA-2-PNET", "RIA-2-MC", "1234" }, courses.Select(c => c.CourseId));
        Assert.Equal(new UserCourse("RIA-2-PNET", new LocalizedText("Platforma .NET", ".NET Platform"), "2026/2027-Z"), courses[0]);
        Assert.Equal("Modelowanie cyfrowe", courses[1].Name.Get("en"));
        Assert.Equal("1234", courses[2].Name.Pl);
    }

    [Fact]
    public async Task Wydzialy_PubliczneWydzialyPodJednostkaGlowna()
    {
        await SignInAsync();
        var handler = Routes(new()
        {
            ["fac/subfaculties_deep"] = _ => """["RAU", "RIB", "RAU-1", "RM-S1"]""",
            ["fac/faculties"] = _ => """
                {
                  "RAU": {"id": "RAU", "name": {"pl": "Wydział Automatyki, Elektroniki i Informatyki", "en": "Faculty of Automatic Control"}, "is_public": true},
                  "RIB": {"id": "RIB", "name": {"pl": "Wydział Budownictwa", "en": ""}, "is_public": true},
                  "RAU-1": {"id": "RAU-1", "name": {"pl": "Katedra Informatyki", "en": ""}, "is_public": true},
                  "RM-S1": {"id": "RM-S1", "name": {"pl": "Wydział Mechaniczny (stary)", "en": ""}, "is_public": false}
                }
                """,
        });

        var faculties = await DataSource(handler).GetFacultiesAsync(Ct);

        Assert.Equal(new[] { "RAU", "RIB" }, faculties.Select(f => f.Id));
        Assert.Equal("Wydział Budownictwa", faculties[1].Name.Get("en"));
        Assert.Equal("fac_id=R", handler.Requests[0].Body);
        Assert.Equal("fac_ids=" + Uri.EscapeDataString("RAU|RIB|RAU-1|RM-S1") + "&fields=" + Uri.EscapeDataString("id|name|is_public"), handler.Requests[1].Body);
    }

    [Fact]
    public async Task Wydzialy_UczelniaBezJednostkiGlownej_PustaListaBezZapytania()
    {
        var other = new UsosUniversity("uw", "Uniwersytet Warszawski", new Uri("https://usosapps.uw.edu.pl/"), "K", "S");
        await SignInAsync("uw");
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, "[]");
        var source = new UsosDataSource(
            UsosConfiguration.Valid(new UsosOptions([Polsl, other], Polsl)),
            _auth,
            new FakeHttpClientFactory(handler),
            new OAuthSigner(FixedTimeProvider.FromUnixSeconds(1_700_000_000), () => "staly-nonce"),
            new UsosRequestLimiter());

        Assert.Empty(await source.GetFacultiesAsync(Ct));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Budynki_OsobnoDlaKazdegoWydzialu_ZPrzypisaniem()
    {
        await SignInAsync();
        var handler = Routes(new()
        {
            ["geo/building_index"] = body => Form(body, "fac_ids") switch
            {
                "RAU" => """[{"id": "BU/0022", "name": {"pl": "Budynek AEI", "en": "AEI building"}}, {"id": "BU/0030", "name": {"pl": "Budynek wspólny", "en": ""}}]""",
                _ => """[{"id": "BU/0030", "name": {"pl": "Budynek wspólny", "en": ""}}]""",
            },
        });

        var buildings = await DataSource(handler).GetBuildingsAsync(["RAU", "RIB"], Ct);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(new[] { "RAU" }, buildings.Single(b => b.Id == "BU/0022").FacultyIds);
        Assert.Equal(new[] { "RAU", "RIB" }, buildings.Single(b => b.Id == "BU/0030").FacultyIds.Order());
        Assert.Equal("Budynek wspólny", buildings.Single(b => b.Id == "BU/0030").Name.Get("en"));
    }

    [Fact]
    public async Task Budynki_BezWydzialow_WszystkieBezPrzypisania()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, """[{"id": "BU/0001", "name": null}]""");

        var building = Assert.Single(await DataSource(handler).GetBuildingsAsync([], Ct));

        Assert.Equal("fields=" + Uri.EscapeDataString("id|name"), Assert.Single(handler.Requests).Body);
        Assert.Empty(building.FacultyIds);
        Assert.Equal("BU/0001", building.Name.Pl);
    }

    [Fact]
    public async Task Sale_TylkoDydaktyczne_WPartiachBudynkow()
    {
        await SignInAsync();
        var handler = Routes(new()
        {
            ["geo/buildings2"] = body => "{" + string.Join(",", Form(body, "building_ids").Split('|').Select(id => id switch
            {
                "BU/0022" => """
                    "BU/0022": {"id": "BU/0022", "rooms": [
                      {"id": 1456, "number": "427", "type": "D", "capacity": 30},
                      {"id": 1457, "number": "428", "type": "P", "capacity": null},
                      {"id": 1458, "number": 104, "type": null, "capacity": null}
                    ]}
                    """,
                _ => $"\"{id}\": null",
            })) + "}",
        });
        var ids = Enumerable.Range(1, 25).Select(i => i == 1 ? "BU/0022" : $"BU/{i:0000}").ToList();

        var rooms = await DataSource(handler).GetRoomsAsync(ids, Ct);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("id|rooms[id|number|type|capacity]", Form(handler.Requests[0].Body, "fields"));
        Assert.Equal(new[] { "1456/427/30", "1458/104/" }, rooms.Select(r => $"{r.Id}/{r.Number}/{r.Capacity}"));
        Assert.All(rooms, r => Assert.Equal("BU/0022", r.BuildingId));
    }

    [Theory]
    [InlineData("en", "en")]
    [InlineData("pl", "pl")]
    [InlineData("de", "pl")]
    public async Task Subskrypcja_LinkWebcal_JezykKalendarza(string language, string expectedLang)
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(
            HttpStatusCode.OK,
            """{"webcal_url": "webcal://usosapi.polsl.pl/services/tt/upcoming_ical?lang=pl&user_id=123456&key=abc123"}""");

        var url = await DataSource(handler).GetTimetableShareUrlAsync(language, Ct);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/tt/upcoming_share"), request.Url);
        Assert.Equal("lang=" + expectedLang, request.Body);
        Assert.Contains("oauth_token=\"ACC-TOKEN\"", request.Authorization);
        Assert.Equal("webcal", url.Scheme);
        Assert.Equal("webcal://usosapi.polsl.pl/services/tt/upcoming_ical?lang=pl&user_id=123456&key=abc123", url.ToString());
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"webcal_url": ""}""")]
    [InlineData("""{"webcal_url": "nie adres"}""")]
    public async Task Subskrypcja_BrakAdresu_BladBezTresci(string response)
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, response);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => DataSource(handler).GetTimetableShareUrlAsync("pl", Ct));

        Assert.Contains("tt/upcoming_share", error.Message);
    }

    [Fact]
    public async Task Subskrypcja_OdrzuconyToken_KonczySesje()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.Unauthorized, Fixture("error_401.json"));

        var error = await Assert.ThrowsAsync<UsosApiException>(() => DataSource(handler).GetTimetableShareUrlAsync("pl", Ct));

        Assert.Equal(UsosErrorKind.Unauthorized, error.Kind);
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
