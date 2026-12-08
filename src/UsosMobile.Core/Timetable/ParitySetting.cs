namespace UsosMobile.Core.Timetable;

/// <summary>
/// Ustawienie parzystości semestru wybrane przez użytkownika (zapamiętywane osobno dla semestru).
/// Działa tylko wtedy, gdy dane z USOS nie rozstrzygają parzystości – USOS ma pierwszeństwo.
/// </summary>
public enum ParitySetting
{
    /// <summary>Bez wyboru: według USOS, a bez danych z USOS tydzień 1 nieparzysty.</summary>
    Auto,

    /// <summary>Semestr zaczyna się od tygodnia nieparzystego.</summary>
    StartsOdd,

    /// <summary>Semestr zaczyna się od tygodnia parzystego.</summary>
    StartsEven,
}
