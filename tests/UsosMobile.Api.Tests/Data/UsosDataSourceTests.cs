using System.Net;
using UsosMobile.Api.Client;
using UsosMobile.Api.Configuration;
using UsosMobile.Api.Data;
using UsosMobile.Api.OAuth;
using UsosMobile.Api.Tests.Client;
using UsosMobile.Api.Tests.OAuth;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Timetable;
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

    private const string TimetableFields =
        "type|start_time|end_time|name|url|course_id|course_name|classtype_id|classtype_name|unit_id|"
        + "group_number|building_id|building_name|room_id|room_number|lecturer_ids|frequency";

    private async Task<IReadOnlyList<TimetableActivity>> TimetableFromFixtureAsync()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, Fixture("tt_student.json"));
        return await DataSource(handler).GetStudentTimetableAsync(new DateOnly(2026, 10, 5), 7, Ct);
    }

    private async Task<TimetableActivity> SingleActivityAsync(string json)
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, $"[{json}]");
        return Assert.Single(await DataSource(handler).GetStudentTimetableAsync(new DateOnly(2026, 10, 5), 7, Ct));
    }

    [Fact]
    public async Task PlanZajec_ZapytanieZParametrami()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, "[]");

        var activities = await DataSource(handler).GetStudentTimetableAsync(new DateOnly(2026, 10, 5), 7, Ct);

        Assert.Empty(activities);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/services/tt/student"), request.Url);
        Assert.Equal("start=2026-10-05&days=7&fields=" + Uri.EscapeDataString(TimetableFields), request.Body);
        Assert.Contains("oauth_token=\"ACC-TOKEN\"", request.Authorization);
    }

    [Fact]
    public async Task PlanZajec_ZajeciaGrupy_MapowanieWszystkichPol()
    {
        var activities = await TimetableFromFixtureAsync();

        Assert.Equal(5, activities.Count);
        var lab = activities[0];
        Assert.Equal(ActivityKind.ClassGroup, lab.Kind);
        Assert.Equal(new DateTime(2026, 10, 7, 13, 30, 0), lab.Start);
        Assert.Equal(new DateTime(2026, 10, 7, 16, 45, 0), lab.End);
        Assert.Equal(DateTimeKind.Unspecified, lab.Start.Kind);
        Assert.Equal(".NET Platform - Laboratory", lab.Name.Get("en"));
        Assert.StartsWith("https://usosweb.polsl.pl/", lab.Url);
        Assert.Equal("RIA-2-PNET", lab.CourseId);
        Assert.Equal("Platforma .NET", lab.CourseName?.Get("pl"));
        Assert.Equal("LAB", lab.ClassTypeId);
        Assert.Equal("Laboratory", lab.ClassTypeName?.Get("en"));
        Assert.Equal("123456", lab.UnitId);
        Assert.Equal("1", lab.GroupNumber);
        Assert.Equal("BU/0022", lab.BuildingId);
        // Pusta nazwa angielska → polska.
        Assert.Equal("Wydział Automatyki, Elektroniki i Informatyki", lab.BuildingName?.Get("en"));
        Assert.Equal("1456", lab.RoomId);
        Assert.Equal("427", lab.RoomNumber);
        Assert.Equal(new[] { "11111", "22222" }, lab.LecturerIds);
        Assert.Equal(ActivityFrequency.EveryFortnightOdd, lab.Frequency);
    }

    [Fact]
    public async Task PlanZajec_PotwierdzoneSpotkanieBezSali_PustePolaToNull()
    {
        var lecture = (await TimetableFromFixtureAsync())[1];

        Assert.Equal(ActivityKind.ClassGroupConfirmed, lecture.Kind);
        Assert.Equal("654321", lecture.UnitId);
        Assert.Equal("1", lecture.GroupNumber);
        Assert.Null(lecture.Url);
        Assert.Null(lecture.BuildingId);
        Assert.Null(lecture.BuildingName);
        Assert.Null(lecture.RoomId);
        Assert.Null(lecture.RoomNumber);
        Assert.Empty(lecture.LecturerIds);
        Assert.Equal(ActivityFrequency.Unknown, lecture.Frequency);
    }

    [Fact]
    public async Task PlanZajec_SpotkanieEgzaminINieznanyTyp()
    {
        var activities = await TimetableFromFixtureAsync();

        var meeting = activities[2];
        Assert.Equal(ActivityKind.Meeting, meeting.Kind);
        Assert.Null(meeting.CourseId);
        Assert.Empty(meeting.LecturerIds);

        var exam = activities[3];
        Assert.Equal(ActivityKind.Exam, exam.Kind);
        Assert.Equal("RIA-2-SOC", exam.CourseId);
        Assert.Equal("732a", exam.RoomNumber);
        Assert.Null(exam.ClassTypeId);

        var unknown = activities[4];
        Assert.Equal(ActivityKind.Unknown, unknown.Kind);
        Assert.Equal("Coś nowego", unknown.Name.Get("en"));
    }

    [Theory]
    [InlineData("\"every_week\"", ActivityFrequency.EveryWeek)]
    [InlineData("\"every_fortnight\"", ActivityFrequency.EveryFortnight)]
    [InlineData("\"every_fortnight_even\"", ActivityFrequency.EveryFortnightEven)]
    [InlineData("\"every_month\"", ActivityFrequency.Other)]
    [InlineData("null", ActivityFrequency.Unknown)]
    public async Task PlanZajec_Czestotliwosc(string frequency, ActivityFrequency expected)
    {
        var activity = await SingleActivityAsync(
            $$"""{"type":"classgroup","start_time":"2026-10-07 08:00:00","end_time":"2026-10-07 09:30:00","name":null,"frequency":{{frequency}}}""");

        Assert.Equal(expected, activity.Frequency);
        Assert.Equal("", activity.Name.Get("pl"));
    }

    [Theory]
    [InlineData("2026-10-07T13:30:00", "2026-10-07 15:00:00")]
    [InlineData("2026-10-07 13:30:00", null)]
    [InlineData("2026-10-07 13:30:00", "2026-10-07 12:00:00")]
    public async Task PlanZajec_ZlyCzas_InvalidResponse(string start, string? end)
    {
        await SignInAsync();
        var endJson = end is null ? "null" : $"\"{end}\"";
        var handler = FakeHttpMessageHandler.Returning(
            HttpStatusCode.OK,
            $$"""[{"type":"classgroup","start_time":"{{start}}","end_time":{{endJson}},"name":null}]""");

        var error = await Assert.ThrowsAsync<UsosApiException>(
            () => DataSource(handler).GetStudentTimetableAsync(new DateOnly(2026, 10, 5), 7, Ct));

        Assert.Equal(UsosErrorKind.InvalidResponse, error.Kind);
    }

    [Fact]
    public async Task PlanZajec_IdentyfikatorObiektem_InvalidResponse()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(
            HttpStatusCode.OK,
            """[{"type":"classgroup","start_time":"2026-10-07 08:00:00","end_time":"2026-10-07 09:30:00","name":null,"unit_id":{"x":1}}]""");

        var error = await Assert.ThrowsAsync<UsosApiException>(
            () => DataSource(handler).GetStudentTimetableAsync(new DateOnly(2026, 10, 5), 7, Ct));

        Assert.Equal(UsosErrorKind.InvalidResponse, error.Kind);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public async Task PlanZajec_LiczbaDniPozaZakresem_WyjatekBezZapytania(int days)
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.OK, "[]");

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => DataSource(handler).GetStudentTimetableAsync(new DateOnly(2026, 10, 5), days, Ct));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task PlanZajec_Odpowiedz401_KonczySesje()
    {
        await SignInAsync();
        var handler = FakeHttpMessageHandler.Returning(HttpStatusCode.Unauthorized, Fixture("error_401.json"));

        var error = await Assert.ThrowsAsync<UsosApiException>(
            () => DataSource(handler).GetStudentTimetableAsync(new DateOnly(2026, 10, 5), 7, Ct));

        Assert.Equal(UsosErrorKind.Unauthorized, error.Kind);
        Assert.False(_auth.IsSignedIn);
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
