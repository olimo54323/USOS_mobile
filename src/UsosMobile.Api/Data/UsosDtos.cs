using System.Text.Json.Serialization;

namespace UsosMobile.Api.Data;

/// <summary>Odpowiedź <c>users/user</c> dla pól <c>id|first_name|last_name|student_number</c>.</summary>
/// <param name="Id">Identyfikator użytkownika.</param>
/// <param name="FirstName">Imię.</param>
/// <param name="LastName">Nazwisko.</param>
/// <param name="StudentNumber">Numer albumu (może być <c>null</c>).</param>
internal sealed record UserDto(string Id, string FirstName, string LastName, string? StudentNumber);

/// <summary>Typ <c>LangDict</c> USOS: tekst po polsku i angielsku (każdy może być <c>null</c>).</summary>
/// <param name="Pl">Tekst po polsku.</param>
/// <param name="En">Tekst po angielsku.</param>
internal sealed record LangDictDto(string? Pl, string? En);

/// <summary>Element odpowiedzi <c>terms/terms_index</c>; daty w formacie <c>yyyy-mm-dd</c>.</summary>
/// <param name="Id">Identyfikator cyklu.</param>
/// <param name="Name">Nazwa cyklu.</param>
/// <param name="StartDate">Data rozpoczęcia.</param>
/// <param name="EndDate">Data zakończenia zajęć.</param>
/// <param name="FinishDate">Data zakończenia cyklu.</param>
/// <param name="IsActive">Czy cykl jest aktywny.</param>
internal sealed record TermDto(
    string Id,
    LangDictDto? Name,
    string StartDate,
    string EndDate,
    string FinishDate,
    bool IsActive);

/// <summary>
/// Element odpowiedzi <c>tt/student</c> (obiekt Activity). Wspólne są <c>type</c>, czasy i <c>name</c>;
/// pozostałe pola zależą od typu (<c>classgroup</c>, <c>classgroup2</c>, <c>meeting</c>, <c>exam</c>) i mogą
/// nie przyjść. Czas w formacie <c>yyyy-mm-dd hh:mm:ss</c>, lokalny.
/// </summary>
/// <param name="Type">Typ zajęć.</param>
/// <param name="StartTime">Początek.</param>
/// <param name="EndTime">Koniec.</param>
/// <param name="Name">Ogólna nazwa.</param>
internal sealed record ActivityDto(string? Type, string? StartTime, string? EndTime, LangDictDto? Name)
{
    /// <summary>Adres strony zajęć.</summary>
    public string? Url { get; init; }

    /// <summary>Identyfikator przedmiotu.</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? CourseId { get; init; }

    /// <summary>Nazwa przedmiotu.</summary>
    public LangDictDto? CourseName { get; init; }

    /// <summary>Identyfikator typu zajęć (<c>classtype_id</c> – w USOS bez podkreślnika w środku).</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? ClasstypeId { get; init; }

    /// <summary>Nazwa typu zajęć (<c>classtype_name</c>).</summary>
    public LangDictDto? ClasstypeName { get; init; }

    /// <summary>Identyfikator jednostki zajęć.</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? UnitId { get; init; }

    /// <summary>Numer grupy.</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? GroupNumber { get; init; }

    /// <summary>Identyfikator budynku.</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? BuildingId { get; init; }

    /// <summary>Nazwa budynku (może być pustym <c>LangDict</c>).</summary>
    public LangDictDto? BuildingName { get; init; }

    /// <summary>Identyfikator sali.</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? RoomId { get; init; }

    /// <summary>Numer sali (może być pusty).</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? RoomNumber { get; init; }

    /// <summary>Identyfikatory prowadzących.</summary>
    [JsonConverter(typeof(UsosIdListConverter))]
    public List<string>? LecturerIds { get; init; }

    /// <summary>Częstotliwość (tylko <c>classgroup</c>).</summary>
    public string? Frequency { get; init; }
}

/// <summary>
/// Odpowiedź <c>courses/user</c> dla pól <c>course_editions[course_id|course_name|term_id]</c>: edycje przedmiotów
/// pogrupowane po cyklach (klucz – identyfikator cyklu).
/// </summary>
/// <param name="CourseEditions">Edycje przedmiotów według cykli.</param>
internal sealed record UserCoursesDto(Dictionary<string, List<CourseEditionDto>>? CourseEditions);

/// <summary>Edycja przedmiotu (<c>course_edition</c>).</summary>
/// <param name="CourseName">Nazwa przedmiotu.</param>
/// <param name="TermId">Cykl.</param>
internal sealed record CourseEditionDto(LangDictDto? CourseName, string? TermId)
{
    /// <summary>Identyfikator przedmiotu.</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? CourseId { get; init; }
}

/// <summary>Jednostka z <c>fac/faculties</c> (pola <c>id|name|is_public</c>).</summary>
/// <param name="Name">Nazwa.</param>
/// <param name="IsPublic">Czy jednostka jest publiczna.</param>
internal sealed record FacultyDto(LangDictDto? Name, bool? IsPublic)
{
    /// <summary>Identyfikator jednostki.</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? Id { get; init; }
}

/// <summary>Budynek z <c>geo/building_index</c> (pola <c>id|name</c>).</summary>
/// <param name="Name">Nazwa budynku.</param>
internal sealed record BuildingDto(LangDictDto? Name)
{
    /// <summary>Identyfikator budynku.</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? Id { get; init; }
}

/// <summary>Budynek z <c>geo/buildings2</c> z salami (pola <c>id|rooms[id|number|type|capacity]</c>).</summary>
/// <param name="Rooms">Sale budynku.</param>
internal sealed record BuildingRoomsDto(List<RoomDto>? Rooms)
{
    /// <summary>Identyfikator budynku.</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? Id { get; init; }
}

/// <summary>Sala (<c>geo/room</c>): typ <c>D</c> – dydaktyczna, <c>P</c> – pokój.</summary>
/// <param name="Type">Typ sali.</param>
/// <param name="Capacity">Liczba miejsc.</param>
internal sealed record RoomDto(string? Type, int? Capacity)
{
    /// <summary>Identyfikator sali.</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? Id { get; init; }

    /// <summary>Numer sali, np. <c>104B</c>.</summary>
    [JsonConverter(typeof(UsosIdConverter))]
    public string? Number { get; init; }
}

/// <summary>Odpowiedź <c>tt/upcoming_share</c>.</summary>
/// <param name="WebcalUrl">Adres subskrypcji (schemat <c>webcal</c>, z sekretnym kluczem).</param>
internal sealed record TimetableShareDto(string? WebcalUrl);
