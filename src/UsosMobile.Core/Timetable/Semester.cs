namespace UsosMobile.Core.Timetable;

/// <summary>
/// Semestr wyznaczony stałymi datami: zimowy od 1 października, letni od 1 marca. Semestr składa się
/// z pełnych tygodni (pon–ndz): od tygodnia 1 do tygodnia przed tygodniem 1 następnego semestru.
/// </summary>
/// <remarks>
/// Tydzień 1 to tydzień pierwszego dnia roboczego od 1. dnia miesiąca. Gdy 1 marca wypada w sobotę
/// lub niedzielę, tydzień 1 zaczyna się w następny poniedziałek, a ten weekend należy jeszcze do
/// poprzedniego semestru. Daty nie pochodzą z USOS (<c>tt/student</c> nie podaje cyklu) – zasada
/// ustalona dla Politechniki Śląskiej.
/// </remarks>
/// <param name="AcademicYear">Pierwszy rok roku akademickiego, np. 2026 dla 2026/2027.</param>
/// <param name="Season">Zimowy albo letni.</param>
public sealed record Semester(int AcademicYear, SemesterSeason Season)
{
    /// <summary>Identyfikator aplikacji (nie USOS), np. <c>2026-Z</c> albo <c>2026-L</c> dla roku 2026/2027.</summary>
    public string Id => $"{AcademicYear}-{(Season == SemesterSeason.Winter ? "Z" : "L")}";

    /// <summary>Umowny pierwszy dzień: 1 października (zimowy) albo 1 marca następnego roku (letni).</summary>
    public DateOnly FirstDay => Season == SemesterSeason.Winter
        ? new DateOnly(AcademicYear, 10, 1)
        : new DateOnly(AcademicYear + 1, 3, 1);

    /// <summary>Poniedziałek tygodnia 1.</summary>
    public DateOnly FirstWeekMonday => WeekStart.Of(FirstWorkingDay(FirstDay));

    /// <summary>Ostatni dzień (niedziela przed tygodniem 1 następnego semestru).</summary>
    public DateOnly LastDay => Next().FirstWeekMonday.AddDays(-1);

    /// <summary>Następny semestr.</summary>
    public Semester Next() => Season == SemesterSeason.Winter
        ? new Semester(AcademicYear, SemesterSeason.Summer)
        : new Semester(AcademicYear + 1, SemesterSeason.Winter);

    /// <summary>Poprzedni semestr.</summary>
    public Semester Previous() => Season == SemesterSeason.Winter
        ? new Semester(AcademicYear - 1, SemesterSeason.Summer)
        : new Semester(AcademicYear, SemesterSeason.Winter);

    /// <summary>Czy dzień należy do tego semestru.</summary>
    /// <param name="date">Dowolny dzień.</param>
    public bool Contains(DateOnly date) => date >= FirstWeekMonday && date <= LastDay;

    /// <summary>Numer tygodnia w semestrze, od 1.</summary>
    /// <param name="date">Dzień należący do semestru.</param>
    /// <exception cref="ArgumentOutOfRangeException">Dzień spoza semestru.</exception>
    public int WeekNumberOf(DateOnly date)
    {
        if (!Contains(date))
        {
            throw new ArgumentOutOfRangeException(nameof(date), date, $"Dzień spoza semestru {Id}.");
        }

        return (WeekStart.Of(date).DayNumber - FirstWeekMonday.DayNumber) / 7 + 1;
    }

    private static DateOnly FirstWorkingDay(DateOnly day) => day.DayOfWeek switch
    {
        DayOfWeek.Saturday => day.AddDays(2),
        DayOfWeek.Sunday => day.AddDays(1),
        _ => day,
    };
}
