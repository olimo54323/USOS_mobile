namespace UsosMobile.Core.Timetable;

/// <summary>Parzystość, jaką USOS przypisuje tygodniowi (z zajęć co dwa tygodnie).</summary>
/// <param name="WeekMonday">Poniedziałek tygodnia (inny dzień jest sprowadzany do poniedziałku).</param>
/// <param name="Parity">Parzystość tego tygodnia według USOS.</param>
public sealed record UsosParitySignal(DateOnly WeekMonday, WeekParity Parity);
