using UsosMobile.Core.Abstractions;
using UsosMobile.Core.Settings;

namespace UsosMobile.Core.Timetable;

/// <summary>
/// Ustawienie parzystości wybrane przez użytkownika, zapamiętane osobno dla każdego semestru (układ tygodni
/// może się zmieniać co semestr). Działa tylko wtedy, gdy USOS nie rozstrzyga (<see cref="WeekParityResolver"/>).
/// </summary>
public sealed class SemesterParitySettings
{
    private readonly ISettingsStore _store;

    /// <summary>Tworzy ustawienia na magazynie ustawień aplikacji.</summary>
    /// <param name="store">Magazyn ustawień (w aplikacji: MAUI <c>Preferences</c>).</param>
    public SemesterParitySettings(ISettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <summary>Ustawienie dla semestru; brak wpisu albo nieznana wartość daje <see cref="ParitySetting.Auto"/>.</summary>
    /// <param name="semester">Semestr.</param>
    public ParitySetting Get(Semester semester)
    {
        var stored = _store.GetString(Key(semester));

        // Tylko nazwy wartości (tak zapisuje Set); liczby i śmieci – jak brak wpisu.
        return !int.TryParse(stored, out _)
               && Enum.TryParse<ParitySetting>(stored, out var setting)
               && Enum.IsDefined(setting)
            ? setting
            : ParitySetting.Auto;
    }

    /// <summary>Zapisuje ustawienie dla semestru.</summary>
    /// <param name="semester">Semestr.</param>
    /// <param name="setting">Ustawienie.</param>
    public void Set(Semester semester, ParitySetting setting) => _store.SetString(Key(semester), setting.ToString());

    /// <summary>Klucz w magazynie ustawień, np. <c>timetable.parity.2026-Z</c>.</summary>
    /// <param name="semester">Semestr.</param>
    public static string Key(Semester semester)
    {
        ArgumentNullException.ThrowIfNull(semester);
        return SettingsKeys.TimetableParityPrefix + semester.Id;
    }
}
