using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Timetable;

/// <summary>
/// Zajęcia z planu USOS (<c>services/tt/student</c>). Pola poza wymaganymi zależą od rodzaju zajęć
/// i mogą być puste.
/// </summary>
/// <remarks>
/// Identyfikatory są tekstem, bo apiref nie mówi, czy USOS zwraca je jako liczby czy napisy.
/// Przechowujemy je, choć E4 ich nie wyświetla – to punkty zaczepienia dla przejść do przedmiotu (E10),
/// prowadzącego (E6) i budynku (E9) oraz klucze reguł ukrycia.
/// </remarks>
/// <param name="Kind">Rodzaj zajęć.</param>
/// <param name="Start">Początek w czasie lokalnym Warszawy (tak podaje USOS; <see cref="DateTimeKind.Unspecified"/>).</param>
/// <param name="End">Koniec w czasie lokalnym Warszawy.</param>
/// <param name="Name">Ogólna nazwa zajęć z USOS.</param>
public sealed record TimetableActivity(
    ActivityKind Kind,
    DateTime Start,
    DateTime End,
    LocalizedText Name)
{
    /// <summary>Adres strony zajęć w USOSweb.</summary>
    public string? Url { get; init; }

    /// <summary>Identyfikator przedmiotu (<c>course_id</c>).</summary>
    public string? CourseId { get; init; }

    /// <summary>Nazwa przedmiotu.</summary>
    public LocalizedText? CourseName { get; init; }

    /// <summary>Identyfikator typu zajęć (<c>classtype_id</c>), np. <c>WYK</c>.</summary>
    public string? ClassTypeId { get; init; }

    /// <summary>Nazwa typu zajęć.</summary>
    public LocalizedText? ClassTypeName { get; init; }

    /// <summary>Identyfikator jednostki zajęć (<c>unit_id</c>); razem z numerem grupy wskazuje grupę.</summary>
    public string? UnitId { get; init; }

    /// <summary>Numer grupy.</summary>
    public string? GroupNumber { get; init; }

    /// <summary>Identyfikator budynku, np. <c>BU/0022</c>.</summary>
    public string? BuildingId { get; init; }

    /// <summary>Nazwa budynku.</summary>
    public LocalizedText? BuildingName { get; init; }

    /// <summary>Identyfikator sali.</summary>
    public string? RoomId { get; init; }

    /// <summary>Numer sali, np. <c>334</c>.</summary>
    public string? RoomNumber { get; init; }

    /// <summary>Identyfikatory prowadzących.</summary>
    public IReadOnlyList<string> LecturerIds { get; init; } = [];

    /// <summary>Częstotliwość zajęć grupy.</summary>
    public ActivityFrequency Frequency { get; init; } = ActivityFrequency.Unknown;

    /// <summary>
    /// Rodzaj miejsca: sala (pola budynku i sali, także puste – zajęcia z USOS), zdalnie albo inne miejsce
    /// opisane w <see cref="LocationText"/>.
    /// </summary>
    public LocationKind LocationKind { get; init; } = LocationKind.Room;

    /// <summary>Zdalnie: link lub informacja o spotkaniu; inne miejsce: jego opis. Może być pusty.</summary>
    public string? LocationText { get; init; }

    /// <summary>Notatka użytkownika.</summary>
    public string? Note { get; init; }

    /// <summary>Identyfikator zajęć własnych, z których powstał ten termin (tylko <see cref="ActivityKind.Custom"/>).</summary>
    public long? CustomActivityId { get; init; }

    /// <summary>Typ zajęć własnych (kolor i nazwa typu).</summary>
    public CustomActivityType? CustomType { get; init; }

    /// <summary>Czy termin został zmieniony przez użytkownika („Modyfikuj”, edycja jednego terminu).</summary>
    public bool IsModified { get; init; }
}
