namespace UsosMobile.Core.Timetable;

/// <summary>Zajęcia w złożonym planie z informacją, czy są ukryte.</summary>
/// <param name="Activity">Zajęcia.</param>
/// <param name="HiddenBy">Pierwsza reguła, która je ukrywa, albo <see langword="null"/>.</param>
public sealed record ComposedActivity(TimetableActivity Activity, HideRule? HiddenBy)
{
    /// <summary>Czy zajęcia są ukryte.</summary>
    public bool IsHidden => HiddenBy is not null;
}

/// <summary>
/// Składa plan z niezależnych źródeł: zajęcia z USOS i reguły ukrycia. Ukryte zajęcia zostają na liście
/// z oznaczeniem (<see cref="ComposedActivity.HiddenBy"/>), żeby „pokaż ukryte” i przywracanie działały bez
/// ponownego pobierania. Kolejność wejścia jest zachowana. (Własne zajęcia dojdą w następnym kroku.)
/// </summary>
public static class TimetableComposer
{
    /// <summary>Oznacza zajęcia ukryte przez reguły.</summary>
    /// <param name="activities">Zajęcia z USOS.</param>
    /// <param name="rules">Reguły ukrycia.</param>
    /// <param name="parityOf">Parzystość tygodnia dla dnia (z <see cref="WeekParityResolver"/>).</param>
    public static IReadOnlyList<ComposedActivity> Compose(
        IEnumerable<TimetableActivity> activities,
        IReadOnlyCollection<HideRule> rules,
        Func<DateOnly, WeekParity> parityOf)
    {
        ArgumentNullException.ThrowIfNull(activities);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(parityOf);

        var result = new List<ComposedActivity>();
        foreach (var activity in activities)
        {
            HideRule? hiddenBy = null;
            if (rules.Count > 0)
            {
                var parity = parityOf(DateOnly.FromDateTime(activity.Start));
                hiddenBy = rules.FirstOrDefault(rule => rule.Matches(activity, parity));
            }

            result.Add(new ComposedActivity(activity, hiddenBy));
        }

        return result;
    }
}
