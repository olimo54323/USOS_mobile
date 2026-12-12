namespace UsosMobile.Core.Calendar;

/// <summary>Wydarzenie w pliku kalendarza (<c>VEVENT</c>).</summary>
/// <param name="Uid">Stały identyfikator (<see cref="CalendarEventUid"/>); ten sam przy kolejnych eksportach.</param>
/// <param name="Start">Początek w czasie lokalnym Warszawy (<see cref="DateTimeKind.Unspecified"/>).</param>
/// <param name="End">Koniec w czasie lokalnym Warszawy.</param>
/// <param name="Summary">Tytuł.</param>
public sealed record CalendarEvent(string Uid, DateTime Start, DateTime End, string Summary)
{
    /// <summary>Miejsce; puste – bez pola <c>LOCATION</c>.</summary>
    public string? Location { get; init; }

    /// <summary>Opis (kolejne wiersze); pusty – bez pola <c>DESCRIPTION</c>.</summary>
    public string? Description { get; init; }

    /// <summary>Adres (link do zajęć zdalnych albo strona zajęć w USOSweb).</summary>
    public Uri? Url { get; init; }
}
