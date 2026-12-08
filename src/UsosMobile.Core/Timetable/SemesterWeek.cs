namespace UsosMobile.Core.Timetable;

/// <summary>Tydzień semestru z numerem i parzystością.</summary>
/// <param name="Semester">Semestr.</param>
/// <param name="Number">Numer tygodnia w semestrze, od 1.</param>
/// <param name="Monday">Poniedziałek tygodnia.</param>
/// <param name="Parity">Parzystość tygodnia.</param>
/// <param name="Source">Skąd wzięła się parzystość.</param>
public sealed record SemesterWeek(
    Semester Semester,
    int Number,
    DateOnly Monday,
    WeekParity Parity,
    ParitySource Source);
