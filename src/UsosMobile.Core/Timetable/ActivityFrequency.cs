namespace UsosMobile.Core.Timetable;

/// <summary>
/// Częstotliwość zajęć grupy (pole <c>frequency</c>, tylko typ <c>classgroup</c>). Zajęcia co dwa tygodnie
/// w tygodnie nieparzyste/parzyste wyznaczają parzystość semestru według USOS (<see cref="UsosParitySignals"/>).
/// </summary>
public enum ActivityFrequency
{
    /// <summary>Brak pola albo wartość nieznana.</summary>
    Unknown,

    /// <summary>Co tydzień (<c>every_week</c>).</summary>
    EveryWeek,

    /// <summary>Co dwa tygodnie bez wskazania parzystości (<c>every_fortnight</c>).</summary>
    EveryFortnight,

    /// <summary>Co dwa tygodnie, tygodnie nieparzyste (<c>every_fortnight_odd</c>).</summary>
    EveryFortnightOdd,

    /// <summary>Co dwa tygodnie, tygodnie parzyste (<c>every_fortnight_even</c>).</summary>
    EveryFortnightEven,

    /// <summary>Inna znana wartość z USOS (np. <c>every_month</c>, <c>once</c>, <c>other</c>).</summary>
    Other,
}
