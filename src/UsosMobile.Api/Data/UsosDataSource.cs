using System.Globalization;
using System.Text.Json.Serialization.Metadata;
using UsosMobile.Api.Client;
using UsosMobile.Api.Configuration;
using UsosMobile.Api.OAuth;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Places;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;

namespace UsosMobile.Api.Data;

/// <summary>
/// Dane z USOS dla zalogowanego użytkownika: zapytania podpisane sesją z <see cref="AuthService"/>,
/// odpowiedzi przepisane z DTO na modele Core.
/// </summary>
/// <remarks>
/// <para>Odrzucony token (401) kończy sesję przez <see cref="AuthService.HandleUnauthorizedAsync"/>,
/// a wyjątek idzie dalej do wywołującego.</para>
/// <para>Bez <c>ConfigureAwait(false)</c>: zdarzenie wygaśnięcia sesji ma przyjść na wątku wywołującego (UI).</para>
/// <para>Dokumenty administracyjne (<c>IUsosDocumentsSource</c>) są w pliku <c>UsosDataSource.Documents.cs</c>.</para>
/// </remarks>
public sealed partial class UsosDataSource : IUsosDataSource, IUsosPlacesSource
{
    private const string UserMethod = "users/user";
    private const string TermsMethod = "terms/terms_index";
    private const string TimetableMethod = "tt/student";
    private const string UserFields = "id|first_name|last_name|student_number";
    private const string CoursesMethod = "courses/user";
    private const string CoursesFields = "course_editions[course_id|course_name|term_id]";
    private const string ShareMethod = "tt/upcoming_share";
    private const string SubfacultiesMethod = "fac/subfaculties_deep";
    private const string FacultiesMethod = "fac/faculties";
    private const string BuildingIndexMethod = "geo/building_index";
    private const string BuildingsMethod = "geo/buildings2";
    private const string FacultyNamePrefix = "Wydział ";

    // Limity liczby identyfikatorów w jednym zapytaniu – apiref ich nie podaje, więc ostrożnie.
    private const int FacultyBatchSize = 50;
    private const int BuildingBatchSize = 20;

    // Jednostka główna uczelni, pod którą leżą wydziały (PolSl: „R”, sprawdzone na żywym API w E3).
    private static readonly Dictionary<string, string> RootFaculties = new(StringComparer.OrdinalIgnoreCase)
    {
        ["polsl"] = "R",
    };

    private static readonly CultureInfo PolishCulture = CultureInfo.GetCultureInfo("pl-PL");

    // Pola wszystkich typów zajęć naraz; USOS zwraca każdemu typowi tylko jego pola.
    private const string TimetableFields =
        "type|start_time|end_time|name|url|course_id|course_name|classtype_id|classtype_name|unit_id|"
        + "group_number|building_id|building_name|room_id|room_number|lecturer_ids|frequency";

    private const int MaxTimetableDays = 7;
    private const string DateFormat = "yyyy-MM-dd";
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss";

    private readonly UsosConfiguration _configuration;
    private readonly AuthService _auth;
    private readonly UsosClientFactory _clients;

    /// <summary>Tworzy źródło danych.</summary>
    /// <param name="configuration">Konfiguracja USOS (adresy i klucze konsumenta uczelni).</param>
    /// <param name="auth">Bieżąca sesja użytkownika.</param>
    /// <param name="httpClientFactory">Fabryka klientów HTTP.</param>
    /// <param name="signer">Podpis OAuth 1.0a.</param>
    /// <param name="limiter">Wspólny limit zapytań.</param>
    public UsosDataSource(
        UsosConfiguration configuration,
        AuthService auth,
        IHttpClientFactory httpClientFactory,
        OAuthSigner signer,
        UsosRequestLimiter limiter)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(auth);

        _configuration = configuration;
        _auth = auth;
        _clients = new UsosClientFactory(httpClientFactory, signer, limiter);
    }

    /// <inheritdoc />
    public async Task<UserProfile> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var user = await CallAsync(
            UserMethod,
            [new("fields", UserFields)],
            UsosJsonContext.Default.UserDto,
            cancellationToken);

        return new UserProfile(
            user.Id,
            user.FirstName,
            user.LastName,
            string.IsNullOrWhiteSpace(user.StudentNumber) ? null : user.StudentNumber);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AcademicTerm>> GetTermsAsync(
        bool activeOnly,
        CancellationToken cancellationToken = default)
    {
        var terms = await CallAsync(
            TermsMethod,
            [new("active_only", activeOnly ? "true" : "false")],
            UsosJsonContext.Default.ListTermDto,
            cancellationToken);

        return [.. terms.Select(ToTerm)];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TimetableActivity>> GetStudentTimetableAsync(
        DateOnly start,
        int days,
        CancellationToken cancellationToken = default)
    {
        // Sprawdzenie przed zapytaniem: USOS odrzuciłby więcej niż 7 dni dopiero po drodze przez sieć.
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(days, MaxTimetableDays);

        var activities = await CallAsync(
            TimetableMethod,
            [
                new("start", start.ToString(DateFormat, CultureInfo.InvariantCulture)),
                new("days", days.ToString(CultureInfo.InvariantCulture)),
                new("fields", TimetableFields),
            ],
            UsosJsonContext.Default.ListActivityDto,
            cancellationToken);

        return [.. activities.Select(ToActivity)];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserCourse>> GetUserCoursesAsync(CancellationToken cancellationToken = default)
    {
        var response = await CallAsync(
            CoursesMethod,
            [new("active_terms_only", "true"), new("fields", CoursesFields)],
            UsosJsonContext.Default.UserCoursesDto,
            cancellationToken);

        var courses = new List<UserCourse>();
        foreach (var (termId, editions) in response.CourseEditions ?? new Dictionary<string, List<CourseEditionDto>>())
        {
            foreach (var edition in editions ?? [])
            {
                if (Blank(edition.CourseId) is { } courseId && courses.All(c => c.CourseId != courseId))
                {
                    courses.Add(new UserCourse(courseId, ToText(edition.CourseName) ?? new LocalizedText(courseId, courseId), edition.TermId ?? termId));
                }
            }
        }

        return courses;
    }

    /// <inheritdoc />
    public async Task<Uri> GetTimetableShareUrlAsync(string language, CancellationToken cancellationToken = default)
    {
        var lang = language == "en" ? "en" : "pl";
        var response = await CallAsync(
            ShareMethod,
            [new("lang", lang)],
            UsosJsonContext.Default.TimetableShareDto,
            cancellationToken);

        // Treść adresu nie trafia do komunikatu błędu – to sekret.
        return Uri.TryCreate(Blank(response.WebcalUrl), UriKind.Absolute, out var url)
            ? url
            : throw new InvalidOperationException($"USOS ({ShareMethod}) nie zwrócił poprawnego adresu kalendarza.");
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Faculty>> GetFacultiesAsync(CancellationToken cancellationToken = default)
    {
        var session = _auth.Session ?? throw new InvalidOperationException("Użytkownik nie jest zalogowany do USOS.");
        if (!RootFaculties.TryGetValue(session.UniversityId, out var root))
        {
            return [];
        }

        // Moduł fac nie ma listy wydziałów: wszystkie jednostki pod główną, a z nich publiczne „Wydział …”.
        var unitIds = await CallAsync(
            SubfacultiesMethod,
            [new("fac_id", root)],
            UsosJsonContext.Default.ListString,
            cancellationToken);

        var batches = await Task.WhenAll(unitIds.Distinct(StringComparer.Ordinal).Chunk(FacultyBatchSize).Select(ids => CallAsync(
            FacultiesMethod,
            [new("fac_ids", string.Join('|', ids)), new("fields", "id|name|is_public")],
            UsosJsonContext.Default.DictionaryStringFacultyDto,
            cancellationToken)));

        return
        [
            .. batches
                .SelectMany(batch => batch.Values)
                .OfType<FacultyDto>()
                .Where(f => f.IsPublic == true
                    && Blank(f.Id) is not null
                    && (f.Name?.Pl ?? "").StartsWith(FacultyNamePrefix, StringComparison.Ordinal))
                .Select(f => new Faculty(f.Id!, ToText(f.Name)!))
                .OrderBy(f => f.Name.Pl, StringComparer.Create(PolishCulture, ignoreCase: true)),
        ];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Building>> GetBuildingsAsync(IReadOnlyList<string> facultyIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(facultyIds);

        // Budynki osobno dla każdego wydziału – tak wiadomo, do którego należą (budynek może mieć kilka wydziałów).
        var queries = new List<(string? FacultyId, KeyValuePair<string, string>[] Arguments)>();
        if (facultyIds.Count == 0)
        {
            queries.Add((null, new KeyValuePair<string, string>[] { new("fields", "id|name") }));
        }

        foreach (var facultyId in facultyIds.Distinct(StringComparer.Ordinal))
        {
            queries.Add((facultyId, new KeyValuePair<string, string>[] { new("fac_ids", facultyId), new("fields", "id|name") }));
        }

        var results = await Task.WhenAll(queries.Select(async query => (
            query.FacultyId,
            Buildings: await CallAsync(BuildingIndexMethod, query.Arguments, UsosJsonContext.Default.ListBuildingDto, cancellationToken))));

        var buildings = new Dictionary<string, (LocalizedText Name, List<string> Faculties)>(StringComparer.Ordinal);
        foreach (var (facultyId, list) in results)
        {
            foreach (var building in list)
            {
                if (Blank(building.Id) is not { } id)
                {
                    continue;
                }

                if (!buildings.TryGetValue(id, out var entry))
                {
                    entry = (ToText(building.Name) ?? new LocalizedText(id, id), []);
                    buildings[id] = entry;
                }

                if (facultyId is not null && !entry.Faculties.Contains(facultyId))
                {
                    entry.Faculties.Add(facultyId);
                }
            }
        }

        return [.. buildings.Select(b => new Building(b.Key, b.Value.Name, b.Value.Faculties))];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Room>> GetRoomsAsync(IReadOnlyList<string> buildingIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(buildingIds);

        var batches = await Task.WhenAll(buildingIds.Distinct(StringComparer.Ordinal).Chunk(BuildingBatchSize).Select(ids => CallAsync(
            BuildingsMethod,
            [new("building_ids", string.Join('|', ids)), new("fields", "id|rooms[id|number|type|capacity]")],
            UsosJsonContext.Default.DictionaryStringBuildingRoomsDto,
            cancellationToken)));

        var rooms = new List<Room>();
        foreach (var (buildingId, building) in batches.SelectMany(batch => batch))
        {
            foreach (var room in building?.Rooms ?? [])
            {
                // Tylko sale dydaktyczne (D); pokoje pracowników (P) nie są miejscem zajęć.
                if (Blank(room.Id) is { } id && Blank(room.Number) is { } number
                    && (room.Type is null || string.Equals(room.Type, "D", StringComparison.OrdinalIgnoreCase)))
                {
                    rooms.Add(new Room(id, number, Blank(building?.Id) ?? buildingId, room.Capacity));
                }
            }
        }

        return rooms;
    }

    private async Task<T> CallAsync<T>(
        string method,
        IEnumerable<KeyValuePair<string, string>> arguments,
        JsonTypeInfo<T> responseType,
        CancellationToken cancellationToken)
    {
        var session = _auth.Session
            ?? throw new InvalidOperationException("Użytkownik nie jest zalogowany do USOS.");
        var university = FindUniversity(session.UniversityId);

        var credentials = new OAuthCredentials(
            university.ConsumerKey,
            university.ConsumerSecret,
            session.AccessToken.Token,
            session.AccessToken.Secret);

        try
        {
            return await _clients.Create().CallAsync(
                university.BaseUrl,
                method,
                arguments,
                credentials,
                responseType,
                cancellationToken);
        }
        catch (UsosApiException ex) when (ex.Kind == UsosErrorKind.Unauthorized)
        {
            // Token cofnięty w USOS lub wygasły: kończymy tę sesję (nie nowszą) i oddajemy błąd wywołującemu.
            await _auth.HandleUnauthorizedAsync(session);
            throw;
        }
    }

    private UsosUniversity FindUniversity(string universityId)
    {
        if (!_configuration.IsValid)
        {
            throw new InvalidOperationException("Brak poprawnej konfiguracji USOS (klucza konsumenta).");
        }

        return _configuration.Options.Universities.FirstOrDefault(
                   u => string.Equals(u.Id, universityId, StringComparison.OrdinalIgnoreCase))
               ?? throw new InvalidOperationException($"Uczelni sesji nie ma w konfiguracji USOS: {universityId}.");
    }

    private static AcademicTerm ToTerm(TermDto term) =>
        new(
            term.Id,
            new LocalizedText(term.Name?.Pl ?? "", term.Name?.En ?? ""),
            ParseDate(term.StartDate, TermsMethod),
            ParseDate(term.EndDate, TermsMethod),
            ParseDate(term.FinishDate, TermsMethod),
            term.IsActive);

    private static TimetableActivity ToActivity(ActivityDto activity)
    {
        var start = ParseDateTime(activity.StartTime);
        var end = ParseDateTime(activity.EndTime);
        if (end < start)
        {
            throw InvalidResponse(TimetableMethod, $"Koniec zajęć przed początkiem: {activity.StartTime} – {activity.EndTime}.");
        }

        return new TimetableActivity(ToKind(activity.Type), start, end, ToText(activity.Name) ?? new LocalizedText("", ""))
        {
            Url = Blank(activity.Url),
            CourseId = Blank(activity.CourseId),
            CourseName = ToText(activity.CourseName),
            ClassTypeId = Blank(activity.ClasstypeId),
            ClassTypeName = ToText(activity.ClasstypeName),
            UnitId = Blank(activity.UnitId),
            GroupNumber = Blank(activity.GroupNumber),
            BuildingId = Blank(activity.BuildingId),
            BuildingName = ToText(activity.BuildingName),
            RoomId = Blank(activity.RoomId),
            RoomNumber = Blank(activity.RoomNumber),
            LecturerIds = activity.LecturerIds ?? [],
            Frequency = ToFrequency(activity.Frequency),
        };
    }

    // Nieznany typ nie jest błędem: apiref zapowiada, że mogą dojść nowe.
    private static ActivityKind ToKind(string? type) => type switch
    {
        "classgroup" => ActivityKind.ClassGroup,
        "classgroup2" => ActivityKind.ClassGroupConfirmed,
        "meeting" => ActivityKind.Meeting,
        "exam" => ActivityKind.Exam,
        _ => ActivityKind.Unknown,
    };

    private static ActivityFrequency ToFrequency(string? frequency) => frequency switch
    {
        null or "" => ActivityFrequency.Unknown,
        "every_week" => ActivityFrequency.EveryWeek,
        "every_fortnight" => ActivityFrequency.EveryFortnight,
        "every_fortnight_odd" => ActivityFrequency.EveryFortnightOdd,
        "every_fortnight_even" => ActivityFrequency.EveryFortnightEven,
        _ => ActivityFrequency.Other,
    };

    // Pusty LangDict (USOS daje go np. przy zajęciach bez budynku) traktujemy jak brak tekstu.
    private static LocalizedText? ToText(LangDictDto? text) =>
        string.IsNullOrWhiteSpace(text?.Pl) && string.IsNullOrWhiteSpace(text?.En)
            ? null
            : new LocalizedText(text?.Pl ?? "", text?.En ?? "");

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static DateTime ParseDateTime(string? value) =>
        DateTime.TryParseExact(value, DateTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : throw InvalidResponse(TimetableMethod, $"Niepoprawny czas w odpowiedzi: {value}.");

    private static DateOnly ParseDate(string? value, string method) =>
        DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw InvalidResponse(method, $"Niepoprawna data w odpowiedzi: {value}.");

    private static UsosApiException InvalidResponse(string method, string message) =>
        new(UsosErrorKind.InvalidResponse, method, usosMessage: message);
}
