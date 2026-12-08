using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Timetable;

/// <summary>Rodzaj miejsca zajęć.</summary>
public enum LocationKind
{
    /// <summary>Sala w budynku uczelni (z katalogu sal albo z USOS).</summary>
    Room,

    /// <summary>Zdalnie – opcjonalny link lub informacja o spotkaniu.</summary>
    Remote,

    /// <summary>Inne miejsce opisane tekstem.</summary>
    Other,
}

/// <summary>
/// Miejsce zajęć własnych i zmienionych terminów: sala (budynek i numer), zdalnie (link lub notatka) albo inne
/// miejsce (tekst).
/// </summary>
/// <param name="Kind">Rodzaj miejsca.</param>
public sealed record ActivityLocation(LocationKind Kind)
{
    /// <summary>Zdalnie: link lub informacja; inne miejsce: opis.</summary>
    public string? Text { get; init; }

    /// <summary>Identyfikator budynku (sala).</summary>
    public string? BuildingId { get; init; }

    /// <summary>Nazwa budynku (sala).</summary>
    public LocalizedText? BuildingName { get; init; }

    /// <summary>Identyfikator sali w USOS (sala z katalogu).</summary>
    public string? RoomId { get; init; }

    /// <summary>Numer sali, np. <c>334</c>; przy sali spoza katalogu – tekst wpisany przez użytkownika.</summary>
    public string? RoomNumber { get; init; }

    /// <summary>Brak miejsca (sala bez danych).</summary>
    public static ActivityLocation None { get; } = new(LocationKind.Room);

    /// <summary>Miejsce zajęć (do wypełnienia formularza).</summary>
    /// <param name="activity">Zajęcia.</param>
    public static ActivityLocation Of(TimetableActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);

        return activity.LocationKind == LocationKind.Room
            ? new ActivityLocation(LocationKind.Room)
            {
                BuildingId = activity.BuildingId,
                BuildingName = activity.BuildingName,
                RoomId = activity.RoomId,
                RoomNumber = activity.RoomNumber,
            }
            : new ActivityLocation(activity.LocationKind) { Text = activity.LocationText };
    }

    /// <summary>Zajęcia z tym miejscem (pola sali wyczyszczone, gdy miejsce nie jest salą).</summary>
    /// <param name="activity">Zajęcia.</param>
    public TimetableActivity ApplyTo(TimetableActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);

        var isRoom = Kind == LocationKind.Room;
        return activity with
        {
            LocationKind = Kind,
            LocationText = isRoom ? null : Blank(Text),
            BuildingId = isRoom ? Blank(BuildingId) : null,
            BuildingName = isRoom ? BuildingName : null,
            RoomId = isRoom ? Blank(RoomId) : null,
            RoomNumber = isRoom ? Blank(RoomNumber) : null,
        };
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
