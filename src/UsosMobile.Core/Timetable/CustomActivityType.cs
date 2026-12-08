namespace UsosMobile.Core.Timetable;

/// <summary>Typ zajęć własnych: nazwa w planie i kolor (kategoria).</summary>
public enum CustomActivityType
{
    /// <summary>Wykład.</summary>
    Lecture,

    /// <summary>Laboratorium.</summary>
    Lab,

    /// <summary>Ćwiczenia.</summary>
    Exercise,

    /// <summary>Seminarium lub projekt.</summary>
    Seminar,

    /// <summary>Kolokwium.</summary>
    Test,

    /// <summary>Egzamin.</summary>
    Exam,

    /// <summary>Konsultacje (np. z promotorem).</summary>
    Consultation,

    /// <summary>Spotkanie (np. koła naukowego).</summary>
    Meeting,

    /// <summary>Inne.</summary>
    Other,
}

/// <summary>Kategoria koloru dla typu zajęć własnych.</summary>
public static class CustomActivityTypes
{
    /// <summary>
    /// Kategoria koloru: typy zajęć jak w USOS, pozostałe (kolokwium, egzamin, konsultacje, spotkanie, inne) –
    /// <see cref="ClassTypeCategory.Other"/>.
    /// </summary>
    /// <param name="type">Typ zajęć własnych.</param>
    public static ClassTypeCategory CategoryOf(CustomActivityType type) => type switch
    {
        CustomActivityType.Lecture => ClassTypeCategory.Lecture,
        CustomActivityType.Lab => ClassTypeCategory.Lab,
        CustomActivityType.Exercise => ClassTypeCategory.Exercise,
        CustomActivityType.Seminar => ClassTypeCategory.Seminar,
        _ => ClassTypeCategory.Other,
    };
}
