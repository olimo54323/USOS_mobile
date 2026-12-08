using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Places;

/// <summary>Wydział uczelni.</summary>
/// <param name="Id">Identyfikator jednostki, np. <c>RAU</c>.</param>
/// <param name="Name">Nazwa, np. „Wydział Automatyki, Elektroniki i Informatyki”.</param>
public sealed record Faculty(string Id, LocalizedText Name);

/// <summary>Budynek uczelni z wydziałami, do których należy.</summary>
/// <param name="Id">Identyfikator budynku, np. <c>BU/0022</c>.</param>
/// <param name="Name">Nazwa budynku.</param>
/// <param name="FacultyIds">Wydziały budynku (pusta – nieznane).</param>
public sealed record Building(string Id, LocalizedText Name, IReadOnlyList<string> FacultyIds);

/// <summary>Sala dydaktyczna.</summary>
/// <param name="Id">Identyfikator sali w USOS.</param>
/// <param name="Number">Numer, np. <c>334</c> albo <c>104B</c>.</param>
/// <param name="BuildingId">Budynek.</param>
/// <param name="Capacity">Liczba miejsc albo <see langword="null"/>.</param>
public sealed record Room(string Id, string Number, string BuildingId, int? Capacity);

/// <summary>Sala z budynkiem – podpowiedź w polu „Sala”.</summary>
/// <param name="Room">Sala.</param>
/// <param name="Building">Budynek sali.</param>
public sealed record RoomChoice(Room Room, Building Building);

/// <summary>
/// Katalog wydziałów, budynków i sal uczelni (z <c>services/fac</c> i <c>services/geo</c>), pobierany rzadko
/// i trzymany w bazie. Wyszukiwanie sal dla pola z podpowiedziami.
/// </summary>
/// <param name="Faculties">Wydziały.</param>
/// <param name="Buildings">Budynki.</param>
/// <param name="Rooms">Sale dydaktyczne.</param>
/// <param name="FetchedAt">Kiedy pobrano z USOS.</param>
public sealed record PlacesCatalog(
    IReadOnlyList<Faculty> Faculties,
    IReadOnlyList<Building> Buildings,
    IReadOnlyList<Room> Rooms,
    DateTimeOffset FetchedAt)
{
    /// <summary>Po jakim czasie katalog pobierany jest ponownie.</summary>
    public static readonly TimeSpan RefreshAfter = TimeSpan.FromDays(30);

    /// <summary>Czy katalog trzeba pobrać ponownie.</summary>
    /// <param name="now">Bieżąca chwila.</param>
    public bool IsStale(DateTimeOffset now) => now - FetchedAt > RefreshAfter || Rooms.Count == 0;

    /// <summary>
    /// Sale pasujące do tekstu: numer sali zaczynający się od tekstu albo nazwa lub identyfikator budynku
    /// zawierające tekst; najpierw dokładny numer, potem po numerze. Wydział zawęża wyniki do jego budynków.
    /// </summary>
    /// <param name="facultyId">Wydział albo <see langword="null"/> – wszystkie.</param>
    /// <param name="query">Wpisany tekst (pusty – wszystkie sale wydziału).</param>
    /// <param name="language">Kod języka nazw (<c>pl</c>/<c>en</c>).</param>
    /// <param name="limit">Najwięcej wyników.</param>
    public IReadOnlyList<RoomChoice> Search(string? facultyId, string? query, string language, int limit)
    {
        var buildings = Buildings
            .Where(b => facultyId is null || b.FacultyIds.Contains(facultyId, StringComparer.Ordinal))
            .ToDictionary(b => b.Id, StringComparer.Ordinal);

        var text = query?.Trim() ?? "";
        return
        [
            .. Rooms
                .Where(r => buildings.ContainsKey(r.BuildingId))
                .Select(r => new RoomChoice(r, buildings[r.BuildingId]))
                .Where(c => text.Length == 0
                    || c.Room.Number.StartsWith(text, StringComparison.OrdinalIgnoreCase)
                    || c.Building.Id.Contains(text, StringComparison.OrdinalIgnoreCase)
                    || c.Building.Name.Get(language).Contains(text, StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => string.Equals(c.Room.Number, text, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(c => c.Room.Number, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.Building.Id, StringComparer.Ordinal)
                .Take(limit),
        ];
    }
}
