namespace UsosMobile.Core.Places;

/// <summary>Zapis katalogu wydziałów, budynków i sal (implementacja w Storage). Katalog jest wspólny dla uczelni.</summary>
public interface IPlacesCatalogRepository
{
    /// <summary>Zapisany katalog uczelni albo <see langword="null"/>.</summary>
    /// <param name="universityId">Uczelnia.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<PlacesCatalog?> GetAsync(string universityId, CancellationToken cancellationToken = default);

    /// <summary>Zapisuje katalog uczelni (zastępuje poprzedni).</summary>
    /// <param name="universityId">Uczelnia.</param>
    /// <param name="catalog">Katalog.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task SaveAsync(string universityId, PlacesCatalog catalog, CancellationToken cancellationToken = default);
}
