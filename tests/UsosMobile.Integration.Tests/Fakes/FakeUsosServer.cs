using System.Net;
using System.Text;
using UsosMobile.Core.Timetable;

namespace UsosMobile.Integration.Tests.Fakes;

// Fałszywy USOS bez sieci: request_token, access_token (sprawdza verifier i request token), users/user,
// terms/terms_index, tt/student i tt/upcoming_share (sprawdzają access token); inne metody z ważnym tokenem – 404.
// Token można cofnąć (→ 401) i można „wyłączyć sieć”.
internal sealed class FakeUsosServer : HttpMessageHandler
{
    private int _timetableRequests;

    public int TimetableRequests => Volatile.Read(ref _timetableRequests);

    public const string RequestToken = "REQ-TOKEN";
    public const string Verifier = "VERIFIER-123";
    public const string AccessToken = "ACC-TOKEN";
    public const string AccessSecret = "ACC-SECRET";

    private volatile bool _revoked;
    private volatile bool _offline;
    private int _userRequests;

    public int UserRequests => Volatile.Read(ref _userRequests);

    public bool Offline
    {
        get => _offline;
        set => _offline = value;
    }

    public void RevokeAccessToken() => _revoked = true;

    /// <summary>
    /// Laboratorium („co dwa tygodnie, nieparzyste”) tylko w nieparzystych tygodniach semestru – jak w prawdziwym
    /// USOS; domyślnie (testy logowania) w każdym tygodniu.
    /// </summary>
    public bool OddLabOnlyInOddWeeks { get; set; }

    public const string ShareUrl = "webcal://usosapi.polsl.pl/services/tt/upcoming_ical?lang=pl&user_id=123456&key=SEKRET";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_offline)
        {
            throw new HttpRequestException("Brak sieci (fałszywy USOS).");
        }

        var authorization = request.Headers.TryGetValues("Authorization", out var values) ? string.Join(",", values) : "";
        var path = request.RequestUri!.AbsolutePath;
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        if (path == "/services/users/user")
        {
            Interlocked.Increment(ref _userRequests);
        }

        if (path == "/services/tt/student")
        {
            Interlocked.Increment(ref _timetableRequests);
        }

        var signedWithAccessToken = !_revoked && authorization.Contains($"oauth_token=\"{AccessToken}\"", StringComparison.Ordinal);

        var response = path switch
        {
            "/services/oauth/request_token" =>
                Text(HttpStatusCode.OK, $"oauth_token={RequestToken}&oauth_token_secret=REQ-SECRET&oauth_callback_confirmed=true"),
            "/services/oauth/access_token" when authorization.Contains($"oauth_verifier=\"{Verifier}\"", StringComparison.Ordinal)
                && authorization.Contains($"oauth_token=\"{RequestToken}\"", StringComparison.Ordinal) =>
                Text(HttpStatusCode.OK, $"oauth_token={AccessToken}&oauth_token_secret={AccessSecret}"),
            "/services/users/user" when signedWithAccessToken =>
                Json(HttpStatusCode.OK, """{"id": "123456", "first_name": "Jan", "last_name": "Kowalski", "student_number": "300001"}"""),
            "/services/terms/terms_index" when signedWithAccessToken =>
                Json(HttpStatusCode.OK, """[{"id": "2025/2026-Z", "name": {"pl": "Semestr zimowy 2025/2026", "en": "Winter semester 2025/2026"}, "start_date": "2025-10-01", "end_date": "2026-02-01", "finish_date": "2026-02-23", "is_active": true}]"""),
            "/services/tt/student" when signedWithAccessToken =>
                Json(HttpStatusCode.OK, Timetable(FormValue(body, "start"), OddLabOnlyInOddWeeks)),
            "/services/tt/upcoming_share" when signedWithAccessToken =>
                Json(HttpStatusCode.OK, $$"""{"webcal_url": "{{ShareUrl}}"}"""),

            // Inne metody (np. katalog sal z formularza zajęć) – „nie ma”, a nie „cofnięty token”, żeby nie wylogować.
            _ when signedWithAccessToken => Json(HttpStatusCode.NotFound, """{"message": "Method not found."}"""),
            _ => Json(HttpStatusCode.Unauthorized, """{"message": "Invalid token.", "error": "invalid_token"}"""),
        };

        return response;
    }

    // Tydzień od dnia „start”: wykład co tydzień (start + 2 dni) i laboratorium w tygodnie nieparzyste (start + 3 dni);
    // laboratorium w każdym tygodniu albo – przy oddLabOnlyInOddWeeks – tylko w nieparzystych tygodniach semestru.
    private static string Timetable(string? start, bool oddLabOnlyInOddWeeks)
    {
        var first = DateOnly.ParseExact(start ?? "", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var lecture = first.AddDays(2).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var lab = first.AddDays(3).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var withLab = !oddLabOnlyInOddWeeks || SemesterCalendar.For(first).WeekNumberOf(first) % 2 == 1;
        var lectureJson = $$"""
              {"type": "classgroup", "start_time": "{{lecture}} 10:00:00", "end_time": "{{lecture}} 11:30:00",
               "name": {"pl": "Platforma .NET - Wykład", "en": ".NET Platform - Lecture"},
               "course_id": "RIA-2-PNET", "course_name": {"pl": "Platforma .NET", "en": ".NET Platform"},
               "classtype_id": "WYK", "classtype_name": {"pl": "Wykład", "en": "Lecture"},
               "unit_id": 100, "group_number": 1, "building_id": "BU/0022",
               "building_name": {"pl": "Budynek AEI", "en": ""}, "room_id": 1, "room_number": "423",
               "lecturer_ids": [11111], "frequency": "every_week"}
            """;
        if (!withLab)
        {
            return "[" + lectureJson + "]";
        }

        return $$"""
            [
            {{lectureJson}},
              {"type": "classgroup", "start_time": "{{lab}} 12:00:00", "end_time": "{{lab}} 13:30:00",
               "name": {"pl": "Platforma .NET - Laboratorium", "en": ".NET Platform - Laboratory"},
               "course_id": "RIA-2-PNET", "course_name": {"pl": "Platforma .NET", "en": ".NET Platform"},
               "classtype_id": "LAB", "classtype_name": {"pl": "Laboratorium", "en": "Laboratory"},
               "unit_id": 101, "group_number": 2, "building_id": "BU/0022",
               "building_name": {"pl": "Budynek AEI", "en": ""}, "room_id": 2, "room_number": "427",
               "lecturer_ids": [22222], "frequency": "every_fortnight_odd"}
            ]
            """;
    }

    private static string? FormValue(string body, string name) =>
        body.Split('&')
            .Select(pair => pair.Split('=', 2))
            .Where(parts => parts.Length == 2 && parts[0] == name)
            .Select(parts => Uri.UnescapeDataString(parts[1]))
            .FirstOrDefault();

    private static HttpResponseMessage Text(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "text/plain") };

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}

// Fabryka klientów HTTP na jednym (fałszywym) handlerze; handler nie jest zwalniany razem z klientem.
internal sealed class SingleHandlerFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
}
