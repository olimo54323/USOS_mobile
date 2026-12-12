namespace UsosMobile.Core.Settings;

/// <summary>
/// Klucze ustawień w magazynie <see cref="Abstractions.ISettingsStore"/>.
/// </summary>
/// <remarks>
/// Zmiana klucza oznacza utratę zapisanej wartości u użytkowników – wtedy potrzebna migracja.
/// </remarks>
public static class SettingsKeys
{
    /// <summary>Klucz trybu jasności motywu.</summary>
    public const string Theme = "settings.theme";

    /// <summary>Klucz języka interfejsu.</summary>
    public const string Language = "settings.language";

    /// <summary>Klucz presetu kolorów.</summary>
    public const string ColorPreset = "settings.colorPreset";

    /// <summary>Klucz uczelni wybranej przy ostatnim udanym logowaniu.</summary>
    /// <remarks>Poza <see cref="AppSettings"/>: zapis z ekranu ustawień nie może go nadpisać.</remarks>
    public const string University = "auth.universityId";

    /// <summary>Klucz właściciela danych lokalnych zalogowanej osoby (<see cref="Auth.CurrentUserKey"/>).</summary>
    /// <remarks>Pusty tekst = brak (wylogowanie); magazyn nie ma usuwania.</remarks>
    public const string UserKey = "auth.userKey";

    /// <summary>Początek klucza ustawienia parzystości semestru; dalej identyfikator semestru, np. <c>2026-Z</c>.</summary>
    public const string TimetableParityPrefix = "timetable.parity.";

    /// <summary>
    /// Początek klucza skrótu ostatniego eksportu planu do pliku <c>.ics</c>; dalej identyfikator semestru.
    /// </summary>
    public const string TimetableExportPrefix = "timetable.export.";
}
