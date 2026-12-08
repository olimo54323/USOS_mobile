using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Timetable;

/// <summary>
/// Zajęcia własne dodane w aplikacji: przedmiot z listy kursów albo własny tytuł (konsultacje, spotkanie koła
/// naukowego), typ, miejsce, godziny i powtarzanie. W planie rozwijane na terminy tygodnia
/// (<see cref="ExpandWeek"/>) jako <see cref="ActivityKind.Custom"/>.
/// </summary>
/// <param name="Title">Nazwa w planie (nazwa przedmiotu albo tekst użytkownika w obu językach).</param>
/// <param name="Type">Typ zajęć.</param>
/// <param name="Recurrence">Pierwszy dzień i powtarzanie.</param>
/// <param name="StartTime">Godzina rozpoczęcia.</param>
/// <param name="EndTime">Godzina zakończenia (po <paramref name="StartTime"/>).</param>
public sealed record CustomActivity(
    LocalizedText Title,
    CustomActivityType Type,
    RecurrenceRule Recurrence,
    TimeOnly StartTime,
    TimeOnly EndTime)
{
    /// <summary>Identyfikator w bazie (0 – jeszcze niezapisane).</summary>
    public long Id { get; init; }

    /// <summary>Przedmiot z listy kursów albo <see langword="null"/> (własny tytuł).</summary>
    public string? CourseId { get; init; }

    /// <summary>Miejsce.</summary>
    public ActivityLocation Location { get; init; } = ActivityLocation.None;

    /// <summary>Notatka.</summary>
    public string? Note { get; init; }

    /// <summary>Kiedy dodano.</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Terminy w tygodniu od poniedziałku <paramref name="monday"/>.</summary>
    /// <param name="monday">Poniedziałek tygodnia.</param>
    /// <param name="parityOf">Parzystość tygodnia dla dnia.</param>
    public IEnumerable<TimetableActivity> ExpandWeek(DateOnly monday, Func<DateOnly, WeekParity> parityOf) =>
        Recurrence.OccurrencesIn(monday, parityOf).Select(ToActivity);

    /// <summary>Termin w danym dniu.</summary>
    /// <param name="day">Dzień.</param>
    public TimetableActivity ToActivity(DateOnly day)
    {
        var activity = new TimetableActivity(ActivityKind.Custom, day.ToDateTime(StartTime), day.ToDateTime(EndTime), Title)
        {
            CourseId = CourseId,
            CourseName = CourseId is null ? null : Title,
            CustomActivityId = Id,
            CustomType = Type,
            Note = string.IsNullOrWhiteSpace(Note) ? null : Note.Trim(),
        };

        return Location.ApplyTo(activity);
    }
}
