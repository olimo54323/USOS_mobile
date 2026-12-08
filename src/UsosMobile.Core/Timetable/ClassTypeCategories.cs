namespace UsosMobile.Core.Timetable;

/// <summary>Przypisanie identyfikatora typu zajęć z USOS do kategorii koloru.</summary>
/// <remarks>
/// Skróty <c>WYK</c>, <c>LAB</c> i <c>LEKT</c> widać w planie USOSweb PolSl; że USOS zwraca je w polu
/// <c>classtype_id</c>, nie jest jeszcze sprawdzone na żywym API. Pozostałe skróty są przypuszczeniem.
/// Nieznany typ daje <see cref="ClassTypeCategory.Other"/>, więc błąd mapowania psuje tylko kolor.
/// </remarks>
public static class ClassTypeCategories
{
    private static readonly Dictionary<string, ClassTypeCategory> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["WYK"] = ClassTypeCategory.Lecture,
        ["LAB"] = ClassTypeCategory.Lab,
        ["CW"] = ClassTypeCategory.Exercise,
        ["LEKT"] = ClassTypeCategory.Exercise,
        ["PROJ"] = ClassTypeCategory.Seminar,
        ["SEM"] = ClassTypeCategory.Seminar,
    };

    /// <summary>Kategoria dla identyfikatora typu zajęć (bez względu na wielkość liter i spacje na brzegach).</summary>
    /// <param name="classTypeId">Identyfikator typu zajęć, np. <c>WYK</c>; może być pusty.</param>
    public static ClassTypeCategory FromClassTypeId(string? classTypeId) =>
        !string.IsNullOrWhiteSpace(classTypeId) && Known.TryGetValue(classTypeId.Trim(), out var category)
            ? category
            : ClassTypeCategory.Other;
}
