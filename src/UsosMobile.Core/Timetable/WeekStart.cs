namespace UsosMobile.Core.Timetable;

/// <summary>Początek tygodnia planu: tydzień trwa od poniedziałku do niedzieli.</summary>
public static class WeekStart
{
    /// <summary>Poniedziałek tygodnia, w którym leży podana data.</summary>
    /// <param name="date">Dowolny dzień tygodnia.</param>
    public static DateOnly Of(DateOnly date)
    {
        // DayOfWeek liczy od niedzieli (0); przesunięcie daje 0 dla poniedziałku i 6 dla niedzieli.
        var daysSinceMonday = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-daysSinceMonday);
    }
}
