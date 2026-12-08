namespace UsosMobile.Core.Timetable;

/// <summary>Kategoria typu zajęć, od której zależy kolor bloku w planie.</summary>
public enum ClassTypeCategory
{
    /// <summary>Inne typy i zajęcia własne.</summary>
    Other,

    /// <summary>Wykład.</summary>
    Lecture,

    /// <summary>Laboratorium.</summary>
    Lab,

    /// <summary>Ćwiczenia, w tym lektorat (ćwiczenia z języka).</summary>
    Exercise,

    /// <summary>Seminarium i projekt.</summary>
    Seminar,
}
