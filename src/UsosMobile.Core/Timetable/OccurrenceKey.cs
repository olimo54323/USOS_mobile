namespace UsosMobile.Core.Timetable;

/// <summary>
/// Klucz pojedynczego terminu (reguły ukrycia i zmiany terminu): zajęcia własne – identyfikator i początek;
/// zajęcia grupy – jednostka, grupa i początek (<c>classgroup</c> i <c>classgroup2</c> tego samego terminu to te
/// same zajęcia); inne – rodzaj, początek i przedmiot (a bez przedmiotu – nazwa).
/// </summary>
/// <param name="Kind">Rodzaj zajęć.</param>
/// <param name="Start">Początek.</param>
/// <param name="UnitId">Jednostka zajęć.</param>
/// <param name="GroupNumber">Numer grupy.</param>
/// <param name="CourseId">Przedmiot.</param>
/// <param name="CustomActivityId">Zajęcia własne.</param>
/// <param name="NamePl">Polska nazwa (zajęcia bez przedmiotu).</param>
internal readonly record struct OccurrenceKey(
    ActivityKind Kind,
    DateTime? Start,
    string? UnitId,
    string? GroupNumber,
    string? CourseId,
    long? CustomActivityId,
    string NamePl)
{
    public static OccurrenceKey Of(TimetableActivity activity) =>
        new(activity.Kind, activity.Start, activity.UnitId, activity.GroupNumber, activity.CourseId, activity.CustomActivityId, activity.Name.Pl);

    public bool Matches(TimetableActivity activity)
    {
        if (Start != activity.Start)
        {
            return false;
        }

        if (CustomActivityId is { } id)
        {
            return activity.CustomActivityId == id;
        }

        if (activity.CustomActivityId is not null)
        {
            return false;
        }

        if (HideRule.IsClassGroup(activity) && HasText(UnitId))
        {
            return Kind is ActivityKind.ClassGroup or ActivityKind.ClassGroupConfirmed
                && Same(UnitId, activity.UnitId)
                && Same(GroupNumber, activity.GroupNumber);
        }

        return Kind == activity.Kind
            && string.Equals(CourseId, activity.CourseId, StringComparison.Ordinal)
            && (HasText(CourseId) || string.Equals(NamePl, activity.Name.Pl, StringComparison.Ordinal));
    }

    internal static bool Same(string? expected, string? actual) =>
        HasText(expected) && string.Equals(expected, actual, StringComparison.Ordinal);

    internal static bool HasText(string? value) => !string.IsNullOrWhiteSpace(value);
}
