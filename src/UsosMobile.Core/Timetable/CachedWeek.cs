namespace UsosMobile.Core.Timetable;

/// <summary>Plan jednego tygodnia zapisany lokalnie, z czasem pobrania z USOS.</summary>
/// <param name="Monday">Poniedziałek tygodnia.</param>
/// <param name="FetchedAt">Kiedy plan pobrano z USOS.</param>
/// <param name="Activities">Zajęcia z USOS w tym tygodniu.</param>
public sealed record CachedWeek(DateOnly Monday, DateTimeOffset FetchedAt, IReadOnlyList<TimetableActivity> Activities)
{
    /// <summary>
    /// Po jakim czasie plan warto odświeżyć w tle przy wejściu na ekran. Starszy plan nadal się pokazuje –
    /// to tylko sygnał do odświeżenia.
    /// </summary>
    public static TimeSpan RefreshAfter { get; } = TimeSpan.FromHours(6);

    /// <summary>Czy plan jest starszy niż <see cref="RefreshAfter"/>.</summary>
    /// <param name="now">Bieżący czas.</param>
    public bool IsStale(DateTimeOffset now) => now - FetchedAt > RefreshAfter;
}
