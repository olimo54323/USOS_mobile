using UsosMobile.Core.Auth;

namespace UsosMobile.Core.Places;

/// <summary>
/// Katalog wydziałów, budynków i sal uczelni zalogowanej osoby: z bazy od razu, a gdy go brak albo jest starszy
/// niż <see cref="PlacesCatalog.RefreshAfter"/> – pobierany z USOS (<see cref="RefreshIfStaleAsync"/>).
/// </summary>
/// <remarks>
/// Pobranie: wydziały → budynki każdego wydziału → sale budynków. Bez wydziałów (uczelnia bez znanej jednostki
/// głównej albo USOS nie przypisuje budynków) katalog ma wszystkie budynki bez przypisania do wydziału.
/// </remarks>
public sealed class PlacesCatalogService
{
    private readonly IPlacesCatalogRepository _repository;
    private readonly IUsosPlacesSource _usos;
    private readonly AuthService _auth;
    private readonly TimeProvider _time;
    private readonly object _lock = new();
    private PlacesCatalog? _catalog;
    private string? _universityId;
    private Task<PlacesCatalog?>? _refreshing;

    /// <summary>Tworzy usługę.</summary>
    /// <param name="repository">Zapis katalogu.</param>
    /// <param name="usos">Wydziały, budynki i sale z USOS.</param>
    /// <param name="auth">Sesja (uczelnia).</param>
    /// <param name="time">Zegar; domyślnie systemowy.</param>
    public PlacesCatalogService(IPlacesCatalogRepository repository, IUsosPlacesSource usos, AuthService auth, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(usos);
        ArgumentNullException.ThrowIfNull(auth);

        _repository = repository;
        _usos = usos;
        _auth = auth;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Katalog z pamięci lub bazy (bez sieci) albo <see langword="null"/>, gdy jeszcze go nie pobrano.</summary>
    /// <param name="cancellationToken">Anulowanie.</param>
    public async Task<PlacesCatalog?> GetAsync(CancellationToken cancellationToken = default)
    {
        if (_auth.Session?.UniversityId is not { } universityId)
        {
            return null;
        }

        if (_catalog is { } cached && _universityId == universityId)
        {
            return cached;
        }

        var stored = await _repository.GetAsync(universityId, cancellationToken).ConfigureAwait(false);
        _catalog = stored;
        _universityId = universityId;
        return stored;
    }

    /// <summary>
    /// Pobiera katalog z USOS, gdy go brak albo jest nieaktualny; zwraca aktualny katalog. Jedno pobranie naraz.
    /// Błąd sieci idzie do wywołującego (zapisany katalog zostaje).
    /// </summary>
    /// <param name="cancellationToken">Anulowanie.</param>
    public async Task<PlacesCatalog?> RefreshIfStaleAsync(CancellationToken cancellationToken = default)
    {
        var current = await GetAsync(cancellationToken).ConfigureAwait(false);
        if (_auth.Session?.UniversityId is not { } universityId || (current is not null && !current.IsStale(_time.GetUtcNow())))
        {
            return current;
        }

        Task<PlacesCatalog?> refreshing;
        lock (_lock)
        {
            if (_refreshing is null || _refreshing.IsCompleted)
            {
                _refreshing = DownloadAsync(universityId);
            }

            refreshing = _refreshing;
        }

        return await refreshing.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<PlacesCatalog?> DownloadAsync(string universityId)
    {
        var ct = CancellationToken.None;
        var faculties = await _usos.GetFacultiesAsync(ct).ConfigureAwait(false);
        IReadOnlyList<Building> buildings = faculties.Count > 0
            ? await _usos.GetBuildingsAsync([.. faculties.Select(f => f.Id)], ct).ConfigureAwait(false)
            : [];

        if (buildings.Count == 0)
        {
            buildings = await _usos.GetBuildingsAsync([], ct).ConfigureAwait(false);
        }

        var rooms = await _usos.GetRoomsAsync([.. buildings.Select(b => b.Id)], ct).ConfigureAwait(false);
        var catalog = new PlacesCatalog(faculties, buildings, rooms, _time.GetUtcNow());

        // Wylogowanie lub inna uczelnia w trakcie pobierania – katalog i tak jest uczelni, z której go pobrano.
        await _repository.SaveAsync(universityId, catalog, ct).ConfigureAwait(false);
        if (_auth.Session?.UniversityId == universityId)
        {
            _catalog = catalog;
            _universityId = universityId;
        }

        return catalog;
    }
}
