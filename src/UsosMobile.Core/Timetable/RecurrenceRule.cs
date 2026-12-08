namespace UsosMobile.Core.Timetable;

/// <summary>Jak często powtarzają się zajęcia własne.</summary>
public enum RepeatKind
{
    /// <summary>Jednorazowo.</summary>
    Once,

    /// <summary>Co tydzień.</summary>
    Weekly,

    /// <summary>W tygodnie nieparzyste.</summary>
    OddWeeks,

    /// <summary>W tygodnie parzyste.</summary>
    EvenWeeks,
}

/// <summary>
/// Powtarzanie zajęć własnych: od dnia <see cref="First"/> w ten sam dzień tygodnia do <see cref="Until"/>
/// (włącznie; <see langword="null"/> – bez końca). Parzystość tygodni tak jak w nagłówku planu
/// (<see cref="WeekParityResolver"/>), więc zmiana ustawienia parzystości przesuwa też te zajęcia.
/// </summary>
/// <param name="Kind">Rodzaj powtarzania.</param>
/// <param name="First">Pierwszy dzień (dla <see cref="RepeatKind.Once"/> – jedyny).</param>
/// <param name="Until">Ostatni możliwy dzień albo <see langword="null"/>.</param>
public sealed record RecurrenceRule(RepeatKind Kind, DateOnly First, DateOnly? Until = null)
{
    /// <summary>Dni zajęć w tygodniu od poniedziałku <paramref name="monday"/>.</summary>
    /// <param name="monday">Poniedziałek tygodnia.</param>
    /// <param name="parityOf">Parzystość tygodnia dla dnia.</param>
    public IEnumerable<DateOnly> OccurrencesIn(DateOnly monday, Func<DateOnly, WeekParity> parityOf)
    {
        ArgumentNullException.ThrowIfNull(parityOf);

        var weekStart = WeekStart.Of(monday);
        if (Kind == RepeatKind.Once)
        {
            if (First >= weekStart && First < weekStart.AddDays(7))
            {
                yield return First;
            }

            yield break;
        }

        // Ten sam dzień tygodnia co pierwszy termin.
        var day = weekStart.AddDays(((int)First.DayOfWeek + 6) % 7);
        if (day < First || (Until is { } until && day > until))
        {
            yield break;
        }

        var matches = Kind switch
        {
            RepeatKind.OddWeeks => parityOf(day) == WeekParity.Odd,
            RepeatKind.EvenWeeks => parityOf(day) == WeekParity.Even,
            _ => true,
        };

        if (matches)
        {
            yield return day;
        }
    }
}
