using UsosMobile.Core.Calendar;
using UsosMobile.Core.Timetable;
using UsosMobile.Presentation.Localization;

namespace UsosMobile.Presentation.Timetable;

/// <summary>
/// Wydarzenia kalendarza z zajęć planu, z tymi samymi tekstami co szczegóły zajęć (<see cref="TimetableItemViewModel"/>).
/// </summary>
public static class CalendarExportEvents
{
    /// <summary>Wydarzenia w kolejności zajęć.</summary>
    /// <param name="activities">Zajęcia (bez ukrytych).</param>
    /// <param name="localization">Teksty i bieżący język.</param>
    public static IReadOnlyList<CalendarEvent> From(IEnumerable<ComposedActivity> activities, ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(activities);
        ArgumentNullException.ThrowIfNull(localization);

        return [.. activities.Select(activity => Of(activity, localization))];
    }

    private static CalendarEvent Of(ComposedActivity composed, ILocalizationService localization)
    {
        var item = new TimetableItemViewModel(composed.Activity, localization, original: composed.Original, modifiedBy: composed.ModifiedBy);

        // Tytuł: przedmiot i typ zajęć, np. „Platforma .NET (Laboratorium)”.
        var summary = item.ClassTypeText.Length > 0 ? $"{item.Title} ({item.ClassTypeText})" : item.Title;
        var description = string.Join("\n", new[] { item.ClassTypeText, item.GroupText, item.NoteText }.Where(text => text.Length > 0));

        return new CalendarEvent(CalendarEventUid.Of(composed.Original), composed.Activity.Start, composed.Activity.End, summary)
        {
            Location = item.LocationText.Length > 0 ? item.LocationText : null,
            Description = description.Length > 0 ? description : null,
            Url = item.RemoteUrl ?? item.Url,
        };
    }
}
