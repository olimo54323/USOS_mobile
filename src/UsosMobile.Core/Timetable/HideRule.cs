using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Timetable;

/// <summary>Co ukrywa reguła.</summary>
public enum HideTarget
{
    /// <summary>Tylko jeden termin (konkretne zajęcia).</summary>
    Occurrence,

    /// <summary>Wszystkie zajęcia grupy (<c>unit_id</c> + <c>group_number</c>), np. LAB gr. 1.</summary>
    Group,

    /// <summary>Wszystkie zajęcia danego typu z przedmiotu (<c>course_id</c> + <c>classtype_id</c>), np. wykłady.</summary>
    ClassType,

    /// <summary>Wszystkie zajęcia przedmiotu (<c>course_id</c>).</summary>
    Course,

    /// <summary>Wszystkie terminy jednych zajęć własnych (<see cref="HideRule.CustomActivityId"/>).</summary>
    Custom,
}

/// <summary>W które tygodnie działa reguła.</summary>
public enum ParityFilter
{
    /// <summary>Każdy tydzień.</summary>
    Any,

    /// <summary>Tylko tygodnie nieparzyste.</summary>
    Odd,

    /// <summary>Tylko tygodnie parzyste.</summary>
    Even,
}

/// <summary>
/// Reguła ukrycia zajęć z planu: co (<see cref="Target"/>), kiedy (<see cref="From"/>–<see cref="To"/>) i w które
/// tygodnie (<see cref="Parity"/>). Zajęcia pasujące do reguły nie są usuwane, tylko oznaczane jako ukryte
/// (<see cref="TimetableComposer"/>).
/// </summary>
/// <remarks>
/// <para>Reguły grupy, typu i przedmiotu dotyczą tylko zajęć grup (<see cref="ActivityKind.ClassGroup"/>
/// i <see cref="ActivityKind.ClassGroupConfirmed"/> – PolSl zwraca oba), nigdy egzaminów i spotkań: te ukrywa
/// się pojedynczo, żeby egzamin nie zniknął przy okazji ukrycia wykładu.</para>
/// <para>Granice dat są włącznie; brak granicy = bez ograniczenia z tej strony.</para>
/// </remarks>
/// <param name="Target">Co ukrywa reguła.</param>
public sealed record HideRule(HideTarget Target)
{
    /// <summary>Identyfikator w bazie (0 – reguła jeszcze niezapisana).</summary>
    public long Id { get; init; }

    /// <summary>Rodzaj zajęć (dla <see cref="HideTarget.Occurrence"/>).</summary>
    public ActivityKind Kind { get; init; } = ActivityKind.ClassGroup;

    /// <summary>Początek zajęć (dla <see cref="HideTarget.Occurrence"/>).</summary>
    public DateTime? Start { get; init; }

    /// <summary>Jednostka zajęć (grupa i pojedynczy termin zajęć grupy).</summary>
    public string? UnitId { get; init; }

    /// <summary>Numer grupy.</summary>
    public string? GroupNumber { get; init; }

    /// <summary>Przedmiot.</summary>
    public string? CourseId { get; init; }

    /// <summary>Typ zajęć, np. <c>WYK</c>.</summary>
    public string? ClassTypeId { get; init; }

    /// <summary>Zajęcia własne, których dotyczy reguła (pojedynczy termin albo <see cref="HideTarget.Custom"/>).</summary>
    public long? CustomActivityId { get; init; }

    /// <summary>Czy reguła ukrywa zajęcia dodane przez użytkownika (znacznik na liście ukrytych).</summary>
    public bool IsUserAdded => CustomActivityId is not null;

    /// <summary>Nazwa przedmiotu (a bez niej – zajęć) do opisu reguły na liście, także bez planu w pamięci.</summary>
    public LocalizedText Title { get; init; } = new("", "");

    /// <summary>Nazwa typu zajęć do opisu reguły (np. „Laboratorium”).</summary>
    public LocalizedText? ClassTypeName { get; init; }

    /// <summary>Pierwszy dzień działania (włącznie) albo <see langword="null"/> – bez początku.</summary>
    public DateOnly? From { get; init; }

    /// <summary>Ostatni dzień działania (włącznie) albo <see langword="null"/> – bez końca.</summary>
    public DateOnly? To { get; init; }

    /// <summary>W które tygodnie działa reguła (dla pojedynczego terminu zawsze <see cref="ParityFilter.Any"/>).</summary>
    public ParityFilter Parity { get; init; } = ParityFilter.Any;

    /// <summary>Kiedy utworzono (kolejność na liście).</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Czy zajęcia są zajęciami grupy (tylko takie obejmują reguły grupy, typu i przedmiotu).</summary>
    /// <param name="activity">Zajęcia.</param>
    public static bool IsClassGroup(TimetableActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        return activity.Kind is ActivityKind.ClassGroup or ActivityKind.ClassGroupConfirmed;
    }

    /// <summary>
    /// Zakresy dostępne dla zajęć: pojedynczy termin zawsze; grupa, typ i przedmiot – tylko dla zajęć grupy
    /// z potrzebnymi identyfikatorami.
    /// </summary>
    /// <param name="activity">Zajęcia.</param>
    public static IReadOnlyList<HideTarget> TargetsFor(TimetableActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);

        var targets = new List<HideTarget> { HideTarget.Occurrence };
        if (activity.CustomActivityId is not null)
        {
            targets.Add(HideTarget.Custom);
            return targets;
        }

        if (!IsClassGroup(activity))
        {
            return targets;
        }

        if (HasText(activity.UnitId) && HasText(activity.GroupNumber))
        {
            targets.Add(HideTarget.Group);
        }

        if (HasText(activity.CourseId) && HasText(activity.ClassTypeId))
        {
            targets.Add(HideTarget.ClassType);
        }

        if (HasText(activity.CourseId))
        {
            targets.Add(HideTarget.Course);
        }

        return targets;
    }

    /// <summary>Tworzy regułę dla zajęć z kluczami potrzebnymi dla zakresu.</summary>
    /// <param name="activity">Zajęcia, od których zaczyna się ukrywanie.</param>
    /// <param name="target">Zakres; musi być w <see cref="TargetsFor"/>.</param>
    /// <exception cref="ArgumentException">Zakres niedostępny dla tych zajęć.</exception>
    public static HideRule For(TimetableActivity activity, HideTarget target)
    {
        ArgumentNullException.ThrowIfNull(activity);
        if (!TargetsFor(activity).Contains(target))
        {
            throw new ArgumentException($"Zakres {target} jest niedostępny dla tych zajęć.", nameof(target));
        }

        var title = activity.CourseName is { } course && (HasText(course.Pl) || HasText(course.En)) ? course : activity.Name;
        var rule = new HideRule(target) { Title = title, ClassTypeName = activity.ClassTypeName };

        return target switch
        {
            HideTarget.Occurrence => rule with
            {
                Kind = activity.Kind,
                Start = activity.Start,
                UnitId = activity.UnitId,
                GroupNumber = activity.GroupNumber,
                CourseId = activity.CourseId,
                CustomActivityId = activity.CustomActivityId,
            },
            HideTarget.Custom => rule with { CustomActivityId = activity.CustomActivityId },
            HideTarget.Group => rule with { UnitId = activity.UnitId, GroupNumber = activity.GroupNumber, CourseId = activity.CourseId, ClassTypeId = activity.ClassTypeId },
            HideTarget.ClassType => rule with { CourseId = activity.CourseId, ClassTypeId = activity.ClassTypeId },
            _ => rule with { CourseId = activity.CourseId },
        };
    }

    /// <summary>Czy reguła ukrywa zajęcia.</summary>
    /// <param name="activity">Zajęcia.</param>
    /// <param name="weekParity">Parzystość tygodnia zajęć.</param>
    public bool Matches(TimetableActivity activity, WeekParity weekParity)
    {
        ArgumentNullException.ThrowIfNull(activity);

        if (Target == HideTarget.Occurrence)
        {
            return MatchesOccurrence(activity);
        }

        var day = DateOnly.FromDateTime(activity.Start);
        if ((From is { } from && day < from)
            || (To is { } to && day > to)
            || (Parity == ParityFilter.Odd && weekParity != WeekParity.Odd)
            || (Parity == ParityFilter.Even && weekParity != WeekParity.Even))
        {
            return false;
        }

        if (Target == HideTarget.Custom)
        {
            return CustomActivityId is { } id && activity.CustomActivityId == id;
        }

        if (!IsClassGroup(activity))
        {
            return false;
        }

        return Target switch
        {
            HideTarget.Group => Same(UnitId, activity.UnitId) && Same(GroupNumber, activity.GroupNumber),
            HideTarget.ClassType => Same(CourseId, activity.CourseId) && Same(ClassTypeId, activity.ClassTypeId),
            _ => Same(CourseId, activity.CourseId),
        };
    }

    // Klucz terminu wspólny z ActivityOverride (OccurrenceKey); bez przedmiotu porównywana jest nazwa z Title.
    private bool MatchesOccurrence(TimetableActivity activity) =>
        new OccurrenceKey(Kind, Start, UnitId, GroupNumber, CourseId, CustomActivityId, Title.Pl).Matches(activity);

    private static bool Same(string? expected, string? actual) => OccurrenceKey.Same(expected, actual);

    private static bool HasText(string? value) => OccurrenceKey.HasText(value);
}
