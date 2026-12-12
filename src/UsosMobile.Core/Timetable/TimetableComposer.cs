namespace UsosMobile.Core.Timetable;

/// <summary>Zajęcia w złożonym planie z informacją, czy są ukryte i czy zostały zmienione.</summary>
/// <param name="Activity">Zajęcia (po zmianach).</param>
/// <param name="HiddenBy">Pierwsza reguła, która je ukrywa, albo <see langword="null"/>.</param>
public sealed record ComposedActivity(TimetableActivity Activity, HideRule? HiddenBy)
{
    /// <summary>Czy zajęcia są ukryte.</summary>
    public bool IsHidden => HiddenBy is not null;

    /// <summary>Zajęcia przed zmianą (klucz dla kolejnej zmiany); bez zmiany – <see cref="Activity"/>.</summary>
    public TimetableActivity Original { get; init; } = Activity;

    /// <summary>Zmiana, która dotyczy zajęć, albo <see langword="null"/>.</summary>
    public ActivityOverride? ModifiedBy { get; init; }
}

/// <summary>
/// Składa plan tygodnia z niezależnych źródeł: zajęcia z USOS, zajęcia własne, zmiany terminów i reguły ukrycia.
/// Ukryte zajęcia zostają na liście z oznaczeniem (<see cref="ComposedActivity.HiddenBy"/>), żeby „pokaż ukryte”
/// i przywracanie działały bez ponownego pobierania.
/// </summary>
/// <remarks>
/// Kolejność: (1) zajęcia z USOS i rozwinięte zajęcia własne; (2) zmiany – zmieniony termin znika ze swojego
/// miejsca, a wraca w dniu po zmianie (także z innego tygodnia), zmiana grupy przesuwa godziny w tym samym dniu
/// i może ograniczyć zajęcia do tygodni parzystych albo nieparzystych oraz dodać brakujące terminy w tygodniach bez
/// zajęć grupy;
/// (3) reguły ukrycia, sprawdzane na zajęciach po zmianach (tak, jak widać je w planie).
/// </remarks>
public static class TimetableComposer
{
    /// <summary>Oznacza zajęcia ukryte przez reguły (bez zajęć własnych i zmian), w kolejności wejścia.</summary>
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

        return [.. activities.Select(activity => new ComposedActivity(activity, HiddenBy(activity, rules, parityOf)))];
    }

    /// <summary>Składa plan tygodnia; wynik w kolejności rozpoczęcia.</summary>
    /// <param name="monday">Poniedziałek tygodnia.</param>
    /// <param name="usos">Zajęcia z USOS w tym tygodniu.</param>
    /// <param name="custom">Zajęcia własne.</param>
    /// <param name="overrides">Zmiany terminów.</param>
    /// <param name="rules">Reguły ukrycia.</param>
    /// <param name="parityOf">Parzystość tygodnia dla dnia (z <see cref="WeekParityResolver"/>).</param>
    public static IReadOnlyList<ComposedActivity> ComposeWeek(
        DateOnly monday,
        IEnumerable<TimetableActivity> usos,
        IEnumerable<CustomActivity> custom,
        IReadOnlyCollection<ActivityOverride> overrides,
        IReadOnlyCollection<HideRule> rules,
        Func<DateOnly, WeekParity> parityOf)
    {
        ArgumentNullException.ThrowIfNull(usos);
        ArgumentNullException.ThrowIfNull(custom);
        ArgumentNullException.ThrowIfNull(overrides);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(parityOf);

        var weekStart = WeekStart.Of(monday);
        var weekEnd = weekStart.AddDays(7).ToDateTime(TimeOnly.MinValue);
        var source = usos.Concat(custom.SelectMany(c => c.ExpandWeek(weekStart, parityOf))).ToList();

        // Zmiana grupy „dodaj brakujące terminy”: tydzień bez zajęć grupy dostaje termin w tym samym dniu tygodnia
        // (dalej traktowany jak termin z USOS – zmiana godzin, parzystość, zmiana jednego terminu, ukrywanie).
        foreach (var fill in overrides.Where(o => o.Scope == OverrideScope.Group && o.FillsGaps))
        {
            if (fill.GapOccurrenceIn(weekStart) is { } gap && !source.Any(fill.Matches))
            {
                source.Add(gap);
            }
        }

        var shown = new List<(TimetableActivity Activity, TimetableActivity Original, ActivityOverride? Override)>();
        foreach (var activity in source)
        {
            // Zmieniony termin: pokazany niżej w dniu po zmianie (o ile ten dzień jest w tym tygodniu).
            if (overrides.Any(o => o.Scope == OverrideScope.Occurrence && o.Matches(activity)))
            {
                continue;
            }

            var group = overrides.FirstOrDefault(o => o.Scope == OverrideScope.Group && o.Matches(activity));

            // Zmiana grupy „co dwa tygodnie”: termin w tygodniu o innej parzystości się nie odbywa.
            if (group is not null && !group.TakesPlaceIn(parityOf(DateOnly.FromDateTime(activity.Start))))
            {
                continue;
            }

            shown.Add((group?.Apply(activity) ?? activity, activity, group));
        }

        foreach (var change in overrides.Where(o => o.Scope == OverrideScope.Occurrence && o.Replacement is not null))
        {
            var replacement = change.Apply(change.Original);
            if (replacement.Start >= weekStart.ToDateTime(TimeOnly.MinValue) && replacement.Start < weekEnd)
            {
                shown.Add((replacement, change.Original, change));
            }
        }

        return
        [
            .. shown
                .OrderBy(s => s.Activity.Start)
                .ThenBy(s => s.Activity.End)
                .Select(s => new ComposedActivity(s.Activity, HiddenBy(s.Activity, rules, parityOf))
                {
                    Original = s.Original,
                    ModifiedBy = s.Override,
                }),
        ];
    }

    private static HideRule? HiddenBy(TimetableActivity activity, IReadOnlyCollection<HideRule> rules, Func<DateOnly, WeekParity> parityOf)
    {
        if (rules.Count == 0)
        {
            return null;
        }

        var parity = parityOf(DateOnly.FromDateTime(activity.Start));
        return rules.FirstOrDefault(rule => rule.Matches(activity, parity));
    }
}
