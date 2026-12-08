using UsosMobile.Core.Timetable;

namespace UsosMobile.Presentation.Timetable;

/// <summary>Położenie bloku zajęć na siatce planu.</summary>
/// <param name="Item">Blok.</param>
/// <param name="DayIndex">Kolumna dnia (indeks w <see cref="WeekLayoutResult.Days"/>).</param>
/// <param name="Top">Początek jako ułamek wysokości osi godzin (0 – <see cref="WeekLayoutResult.FirstHour"/>).</param>
/// <param name="Height">Wysokość jako ułamek wysokości osi godzin.</param>
/// <param name="Lane">Pod-kolumna w grupie nachodzących na siebie zajęć (od 0).</param>
/// <param name="LaneCount">Liczba pod-kolumn w tej grupie (szerokość bloku = szerokość dnia / liczba).</param>
public sealed record PlacedBlock(TimetableItemViewModel Item, int DayIndex, double Top, double Height, int Lane, int LaneCount);

/// <summary>Siatka planu: pokazane dni, zakres godzin i rozmieszczone bloki.</summary>
/// <param name="Days">Dni (kolumny) od lewej.</param>
/// <param name="FirstHour">Pierwsza godzina osi (pełna).</param>
/// <param name="LastHour">Ostatnia godzina osi (pełna, koniec osi).</param>
/// <param name="Blocks">Bloki zajęć.</param>
public sealed record WeekLayoutResult(IReadOnlyList<DateOnly> Days, int FirstHour, int LastHour, IReadOnlyList<PlacedBlock> Blocks);

/// <summary>
/// Rozmieszczenie zajęć na siatce bez MAUI (rysuje je widok w App). Zajęcia nachodzące na siebie stoją
/// obok siebie w pod-kolumnach, jak w USOSweb.
/// </summary>
public static class WeekLayout
{
    /// <summary>Oś godzin zaczyna się najpóźniej o tej godzinie.</summary>
    public const int DefaultFirstHour = 8;

    /// <summary>Oś godzin kończy się najwcześniej o tej godzinie.</summary>
    public const int DefaultLastHour = 18;

    private const int MinutesPerDay = 24 * 60;

    /// <summary>Rozmieszcza bloki.</summary>
    /// <param name="weekMonday">Dowolny dzień tygodnia (liczy się jego poniedziałek).</param>
    /// <param name="items">Bloki zajęć; spoza pokazanych dni są pomijane.</param>
    /// <param name="mode">Tydzień albo dzień.</param>
    /// <param name="selectedDay">Dzień pokazywany w trybie <see cref="TimetableViewMode.Day"/>.</param>
    public static WeekLayoutResult Arrange(
        DateOnly weekMonday,
        IEnumerable<TimetableItemViewModel> items,
        TimetableViewMode mode,
        DateOnly selectedDay)
    {
        ArgumentNullException.ThrowIfNull(items);

        var all = items.ToList();
        List<DateOnly> days = mode == TimetableViewMode.Day ? [selectedDay] : WeekDays(WeekStart.Of(weekMonday), all);
        var visible = all.Where(item => days.Contains(item.Day)).ToList();

        var firstHour = visible.Count == 0 ? DefaultFirstHour : Math.Min(DefaultFirstHour, visible.Min(StartMinute) / 60);
        var lastHour = visible.Count == 0 ? DefaultLastHour : Math.Max(DefaultLastHour, (visible.Max(EndMinute) + 59) / 60);
        var axisStart = firstHour * 60;
        var axisLength = (double)((lastHour - firstHour) * 60);

        var blocks = new List<PlacedBlock>();
        for (var dayIndex = 0; dayIndex < days.Count; dayIndex++)
        {
            var dayItems = visible
                .Where(item => item.Day == days[dayIndex])
                .OrderBy(StartMinute)
                .ThenBy(EndMinute);
            PlaceDay(dayItems, dayIndex, axisStart, axisLength, blocks);
        }

        return new WeekLayoutResult(days, firstHour, lastHour, blocks);
    }

    // Pon–pt zawsze; sobota, gdy są zajęcia w sobotę lub niedzielę (kolumny bez przerw); niedziela, gdy w niedzielę.
    private static List<DateOnly> WeekDays(DateOnly monday, List<TimetableItemViewModel> items)
    {
        var days = Enumerable.Range(0, 5).Select(monday.AddDays).ToList();
        var saturday = monday.AddDays(5);
        var sunday = monday.AddDays(6);
        var hasSunday = items.Any(item => item.Day == sunday);
        if (hasSunday || items.Any(item => item.Day == saturday))
        {
            days.Add(saturday);
        }

        if (hasSunday)
        {
            days.Add(sunday);
        }

        return days;
    }

    // Grupa = ciąg zajęć, z których każde zaczyna się przed końcem poprzednich; w grupie każde zajęcia
    // dostają pierwszą wolną pod-kolumnę. Stykające się zajęcia (koniec = początek) nie nachodzą na siebie.
    private static void PlaceDay(
        IEnumerable<TimetableItemViewModel> dayItems,
        int dayIndex,
        int axisStart,
        double axisLength,
        List<PlacedBlock> blocks)
    {
        var group = new List<(TimetableItemViewModel Item, int Lane)>();
        var laneEnds = new List<int>();
        var groupEnd = int.MinValue;

        foreach (var item in dayItems)
        {
            var start = StartMinute(item);
            if (group.Count > 0 && start >= groupEnd)
            {
                Flush();
            }

            var lane = laneEnds.FindIndex(end => end <= start);
            if (lane < 0)
            {
                laneEnds.Add(EndMinute(item));
                lane = laneEnds.Count - 1;
            }
            else
            {
                laneEnds[lane] = EndMinute(item);
            }

            group.Add((item, lane));
            groupEnd = Math.Max(groupEnd, EndMinute(item));
        }

        Flush();

        void Flush()
        {
            foreach (var (item, lane) in group)
            {
                var start = StartMinute(item);
                blocks.Add(new PlacedBlock(
                    item,
                    dayIndex,
                    (start - axisStart) / axisLength,
                    (EndMinute(item) - start) / axisLength,
                    lane,
                    laneEnds.Count));
            }

            group.Clear();
            laneEnds.Clear();
            groupEnd = int.MinValue;
        }
    }

    private static int StartMinute(TimetableItemViewModel item) => item.Start.Hour * 60 + item.Start.Minute;

    // Zajęcia przechodzące przez północ kończą się na siatce o północy; koniec przed początkiem – jak początek.
    private static int EndMinute(TimetableItemViewModel item)
    {
        var end = item.End.Date > item.Start.Date ? MinutesPerDay : item.End.Hour * 60 + item.End.Minute;
        return Math.Max(end, StartMinute(item));
    }
}
