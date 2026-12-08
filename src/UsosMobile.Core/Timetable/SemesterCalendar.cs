namespace UsosMobile.Core.Timetable;

/// <summary>Przypisanie dnia do semestru według stałych dat (<see cref="Semester"/>).</summary>
public static class SemesterCalendar
{
    /// <summary>Semestr, do którego należy dzień; każdy dzień ma semestr (sesja i wakacje też).</summary>
    /// <param name="date">Dowolny dzień.</param>
    public static Semester For(DateOnly date)
    {
        // Zimowy semestr roku daty to najpóźniejszy, który może zawierać ten dzień; cofamy się
        // (najwyżej dwa kroki), aż semestr zaczyna się nie później niż tydzień daty.
        var semester = new Semester(date.Year, SemesterSeason.Winter);
        var monday = WeekStart.Of(date);
        while (semester.FirstWeekMonday > monday)
        {
            semester = semester.Previous();
        }

        return semester;
    }
}
