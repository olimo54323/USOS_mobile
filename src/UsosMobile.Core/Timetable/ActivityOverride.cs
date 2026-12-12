using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Timetable;

/// <summary>Czego dotyczy zmiana zajęć („Modyfikuj”).</summary>
public enum OverrideScope
{
    /// <summary>Jeden termin – zastąpiony zmienionymi zajęciami, także w innym dniu.</summary>
    Occurrence,

    /// <summary>Wszystkie terminy grupy (<c>unit_id</c> + <c>group_number</c>) – godziny, miejsce i notatka.</summary>
    Group,
}

/// <summary>
/// Zmiana zajęć wprowadzona przez użytkownika („Modyfikuj” w zajęciach z USOS, „dla tego” w zajęciach własnych).
/// Zapisana obok planu, nie w nim, więc odświeżenie z USOS jej nie kasuje, a usunięcie przywraca oryginał.
/// </summary>
/// <remarks>
/// <para><see cref="OverrideScope.Occurrence"/>: <see cref="Original"/> wskazuje termin (klucz jak w regułach
/// ukrycia), a <see cref="Replacement"/> to zajęcia po zmianie – mogą przypadać w innym tygodniu, dlatego
/// zapisane są w całości.</para>
/// <para><see cref="OverrideScope.Group"/>: dzień zostaje, zmieniają się godziny, miejsce i notatka każdego
/// terminu grupy.</para>
/// </remarks>
/// <param name="Scope">Czego dotyczy zmiana.</param>
/// <param name="Original">Zajęcia przed zmianą (dla grupy – dowolny termin grupy, z którego wzięto klucz).</param>
public sealed record ActivityOverride(OverrideScope Scope, TimetableActivity Original)
{
    /// <summary>Identyfikator w bazie (0 – jeszcze niezapisana).</summary>
    public long Id { get; init; }

    /// <summary>Zajęcia po zmianie (<see cref="OverrideScope.Occurrence"/>).</summary>
    public TimetableActivity? Replacement { get; init; }

    /// <summary>Nowa godzina rozpoczęcia (<see cref="OverrideScope.Group"/>).</summary>
    public TimeOnly? StartTime { get; init; }

    /// <summary>Nowa godzina zakończenia (<see cref="OverrideScope.Group"/>).</summary>
    public TimeOnly? EndTime { get; init; }

    /// <summary>Nowe miejsce (<see cref="OverrideScope.Group"/>).</summary>
    public ActivityLocation? Location { get; init; }

    /// <summary>Notatka (<see cref="OverrideScope.Group"/>).</summary>
    public string? Note { get; init; }

    /// <summary>
    /// W które tygodnie odbywają się zajęcia (<see cref="OverrideScope.Group"/>), np. w USOS co tydzień, a naprawdę
    /// co dwa tygodnie parzyste; terminy w pozostałych tygodniach znikają z planu.
    /// </summary>
    public ParityFilter Weeks { get; init; } = ParityFilter.Any;

    /// <summary>
    /// Czy dodawać brakujące terminy (<see cref="OverrideScope.Group"/>): w tygodniach od <see cref="FillFrom"/> do
    /// <see cref="FillUntil"/>, w których USOS nie ma zajęć grupy, plan dostaje termin w tym samym dniu tygodnia
    /// (np. w USOS co dwa tygodnie, a naprawdę co tydzień). Parzystość z <see cref="Weeks"/> dalej obowiązuje.
    /// </summary>
    public bool FillsGaps { get; init; }

    /// <summary>Pierwszy dzień, od którego dodawane są brakujące terminy; <see langword="null"/> – bez ograniczenia.</summary>
    public DateOnly? FillFrom { get; init; }

    /// <summary>Ostatni dzień, do którego dodawane są brakujące terminy; <see langword="null"/> – bez ograniczenia.</summary>
    public DateOnly? FillUntil { get; init; }

    /// <summary>Kiedy zapisano.</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Zajęcia własne, których dotyczy zmiana (usuwana razem z nimi).</summary>
    public long? CustomActivityId => Original.CustomActivityId;

    /// <summary>Czy zmianę „dla wszystkich” można zapisać dla zajęć: tylko zajęcia grupy z jednostką i grupą.</summary>
    /// <param name="activity">Zajęcia.</param>
    public static bool CanApplyToGroup(TimetableActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        return HideRule.IsClassGroup(activity)
            && OccurrenceKey.HasText(activity.UnitId)
            && OccurrenceKey.HasText(activity.GroupNumber);
    }

    /// <summary>Zmiana jednego terminu.</summary>
    /// <param name="original">Termin przed zmianą.</param>
    /// <param name="replacement">Zajęcia po zmianie.</param>
    public static ActivityOverride ForOccurrence(TimetableActivity original, TimetableActivity replacement)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(replacement);

        return new ActivityOverride(OverrideScope.Occurrence, Unmodified(original))
        {
            Replacement = Unmodified(replacement),
        };
    }

    /// <summary>Zmiana wszystkich terminów grupy.</summary>
    /// <param name="original">Dowolny termin grupy (przed zmianą).</param>
    /// <param name="startTime">Nowa godzina rozpoczęcia.</param>
    /// <param name="endTime">Nowa godzina zakończenia.</param>
    /// <param name="location">Nowe miejsce.</param>
    /// <param name="note">Notatka.</param>
    /// <exception cref="ArgumentException">Zajęcia nie są zajęciami grupy.</exception>
    public static ActivityOverride ForGroup(
        TimetableActivity original,
        TimeOnly startTime,
        TimeOnly endTime,
        ActivityLocation location,
        string? note)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(location);
        if (!CanApplyToGroup(original))
        {
            throw new ArgumentException("Zmiana wszystkich terminów wymaga zajęć grupy.", nameof(original));
        }

        return new ActivityOverride(OverrideScope.Group, Unmodified(original))
        {
            StartTime = startTime,
            EndTime = endTime,
            Location = location,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };
    }

    /// <summary>Czy zmiana dotyczy zajęć (oryginału, przed zmianą).</summary>
    /// <param name="activity">Zajęcia z USOS albo termin zajęć własnych.</param>
    public bool Matches(TimetableActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);

        return Scope == OverrideScope.Occurrence
            ? OccurrenceKey.Of(Original).Matches(activity)
            : CanApplyToGroup(activity)
              && OccurrenceKey.Same(Original.UnitId, activity.UnitId)
              && OccurrenceKey.Same(Original.GroupNumber, activity.GroupNumber);
    }

    /// <summary>Czy termin w tygodniu o danej parzystości się odbywa (zawsze – poza zmianą grupy z <see cref="Weeks"/>).</summary>
    /// <param name="weekParity">Parzystość tygodnia terminu.</param>
    public bool TakesPlaceIn(WeekParity weekParity) => Weeks switch
    {
        ParityFilter.Odd => weekParity == WeekParity.Odd,
        ParityFilter.Even => weekParity == WeekParity.Even,
        _ => true,
    };

    /// <summary>
    /// Brakujący termin do dodania w tygodniu: <see cref="Original"/> przeniesiony na ten sam dzień tygodnia
    /// (przed zmianą godzin i miejsca), o ile zmiana dodaje terminy, a dzień mieści się w zakresie; inaczej
    /// <see langword="null"/>. Czy w tym tygodniu USOS ma już zajęcia grupy, sprawdza <see cref="TimetableComposer"/>.
    /// </summary>
    /// <param name="monday">Dowolny dzień tygodnia; liczy się jego poniedziałek.</param>
    public TimetableActivity? GapOccurrenceIn(DateOnly monday)
    {
        if (Scope != OverrideScope.Group || !FillsGaps)
        {
            return null;
        }

        var originalDay = DateOnly.FromDateTime(Original.Start);
        var dayOffset = ((int)originalDay.DayOfWeek + 6) % 7;
        var day = WeekStart.Of(monday).AddDays(dayOffset);
        if ((FillFrom is { } from && day < from) || (FillUntil is { } until && day > until))
        {
            return null;
        }

        var shift = day.DayNumber - originalDay.DayNumber;
        return Original with { Start = Original.Start.AddDays(shift), End = Original.End.AddDays(shift) };
    }

    /// <summary>Zajęcia po zmianie.</summary>
    /// <param name="activity">Zajęcia pasujące do zmiany (<see cref="Matches"/>).</param>
    public TimetableActivity Apply(TimetableActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);

        if (Scope == OverrideScope.Occurrence)
        {
            return (Replacement ?? activity) with { IsModified = true };
        }

        var day = DateOnly.FromDateTime(activity.Start);
        var changed = activity with
        {
            Start = StartTime is { } start ? day.ToDateTime(start) : activity.Start,
            End = EndTime is { } end ? day.ToDateTime(end) : activity.End,
            Note = Note,
            IsModified = true,
        };

        return Location is { } location ? location.ApplyTo(changed) : changed;
    }

    /// <summary>Nazwa do opisów (przedmiot, a bez niego nazwa zajęć).</summary>
    public LocalizedText Title =>
        Original.CourseName is { } course && (OccurrenceKey.HasText(course.Pl) || OccurrenceKey.HasText(course.En))
            ? course
            : Original.Name;

    private static TimetableActivity Unmodified(TimetableActivity activity) => activity with { IsModified = false };
}
