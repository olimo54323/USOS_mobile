using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using UsosMobile.Core.Timetable;

namespace UsosMobile.Core.Calendar;

/// <summary>
/// Stały identyfikator wydarzenia (<c>UID</c>) z terminu przed zmianami: zajęcia własne – identyfikator i dzień,
/// zajęcia grupy – jednostka, grupa i początek, inne – rodzaj, przedmiot (albo nazwa) i początek.
/// </summary>
/// <remarks>
/// Termin przeniesiony przez „Modyfikuj” zachowuje identyfikator, więc kalendarz, który przy ponownym imporcie
/// rozpoznaje wydarzenia po <c>UID</c>, może je zaktualizować zamiast dodać drugi raz (czy Kalendarz Google tak
/// robi – niesprawdzone). Klucz jest skracany przez SHA-256, żeby identyfikator miał bezpieczne znaki.
/// </remarks>
public static class CalendarEventUid
{
    /// <summary>Domena w identyfikatorze (<c>…@usosmobile</c>).</summary>
    public const string Domain = "usosmobile";

    /// <summary>Identyfikator wydarzenia dla terminu.</summary>
    /// <param name="original">Termin przed zmianami (<see cref="ComposedActivity.Original"/>).</param>
    public static string Of(TimetableActivity original)
    {
        ArgumentNullException.ThrowIfNull(original);

        var key = original.CustomActivityId is { } id
            ? string.Create(CultureInfo.InvariantCulture, $"custom|{id}|{original.Start:yyyy-MM-dd}")
            : HideRule.IsClassGroup(original) && !string.IsNullOrWhiteSpace(original.UnitId)
                ? string.Create(CultureInfo.InvariantCulture, $"group|{original.UnitId}|{original.GroupNumber}|{original.Start:yyyy-MM-ddTHH:mm}")
                : string.Create(CultureInfo.InvariantCulture, $"{original.Kind}|{original.CourseId ?? original.Name.Pl}|{original.Start:yyyy-MM-ddTHH:mm}");

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)), 0, 16).ToLowerInvariant();
        return $"{hash}@{Domain}";
    }
}
