namespace UsosMobile.Core.Places;

/// <summary>
/// Wydziały, budynki i sale z USOS (implementacja w projekcie Api; metody publiczne, ale wywoływane w sesji
/// zalogowanego użytkownika jak pozostałe).
/// </summary>
public interface IUsosPlacesSource
{
    /// <summary>Wydziały uczelni bieżącej sesji (pusta lista, gdy uczelnia nie ma znanej jednostki głównej).</summary>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="InvalidOperationException">Użytkownik nie jest zalogowany.</exception>
    Task<IReadOnlyList<Faculty>> GetFacultiesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Budynki wydziałów (z ich identyfikatorami w <see cref="Building.FacultyIds"/>); pusta lista wydziałów –
    /// wszystkie budynki uczelni bez przypisania.
    /// </summary>
    /// <param name="facultyIds">Wydziały.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<IReadOnlyList<Building>> GetBuildingsAsync(IReadOnlyList<string> facultyIds, CancellationToken cancellationToken = default);

    /// <summary>Sale dydaktyczne budynków.</summary>
    /// <param name="buildingIds">Budynki.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<IReadOnlyList<Room>> GetRoomsAsync(IReadOnlyList<string> buildingIds, CancellationToken cancellationToken = default);
}
