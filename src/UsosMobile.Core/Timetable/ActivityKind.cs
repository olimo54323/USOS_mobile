namespace UsosMobile.Core.Timetable;

/// <summary>Rodzaj zajęć w planie (pole <c>type</c> obiektu Activity z <c>services/tt</c>).</summary>
public enum ActivityKind
{
    /// <summary>Nieznany typ z USOS (apiref zapowiada, że mogą dojść nowe) – pokazywany jak zwykłe zajęcia.</summary>
    Unknown,

    /// <summary>Zajęcia grupy wyliczone z częstotliwości (<c>classgroup</c>).</summary>
    ClassGroup,

    /// <summary>Potwierdzone spotkanie grupy, nie wyliczone (<c>classgroup2</c>).</summary>
    ClassGroupConfirmed,

    /// <summary>Spotkanie niezwiązane z grupą (<c>meeting</c>).</summary>
    Meeting,

    /// <summary>Egzamin (<c>exam</c>).</summary>
    Exam,

    /// <summary>Zajęcia własne dodane w aplikacji (<see cref="CustomActivity"/>), nie z USOS.</summary>
    Custom,
}
