namespace UsosMobile.Core.Timetable;

/// <summary>Skąd wzięła się parzystość semestru (do pokazania obok „P/N” w nagłówku planu).</summary>
public enum ParitySource
{
    /// <summary>Zasada domyślna: tydzień 1 nieparzysty.</summary>
    Default,

    /// <summary>Z danych USOS: zajęć co dwa tygodnie w tygodnie nieparzyste lub parzyste.</summary>
    Usos,

    /// <summary>Z ustawienia użytkownika (gdy USOS nie rozstrzyga).</summary>
    Manual,
}
