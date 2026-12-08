using UsosMobile.Core.Places;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;

namespace UsosMobile.Presentation.Tests.Timetable;

// Zajęcia własne i zmiany terminów w pamięci, z numeracją jak w bazie.
internal sealed class FakeCustomTimetableRepository : ICustomTimetableRepository
{
    private long _nextId = 1;

    public Dictionary<string, List<CustomActivity>> Activities { get; } = new();

    public Dictionary<string, List<ActivityOverride>> Overrides { get; } = new();

    public Exception? SaveError { get; set; }

    public Task<IReadOnlyList<CustomActivity>> GetActivitiesAsync(string ownerKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<CustomActivity>>([.. ListOf(Activities, ownerKey)]);

    public Task<CustomActivity> SaveActivityAsync(string ownerKey, CustomActivity activity, CancellationToken cancellationToken = default)
    {
        if (SaveError is { } error)
        {
            return Task.FromException<CustomActivity>(error);
        }

        var list = ListOf(Activities, ownerKey);
        var saved = activity.Id == 0 ? activity with { Id = _nextId++ } : activity;
        list.RemoveAll(a => a.Id == saved.Id);
        list.Add(saved);
        return Task.FromResult(saved);
    }

    public Task RemoveActivityAsync(string ownerKey, long id, CancellationToken cancellationToken = default)
    {
        ListOf(Activities, ownerKey).RemoveAll(a => a.Id == id);
        ListOf(Overrides, ownerKey).RemoveAll(o => o.CustomActivityId == id);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ActivityOverride>> GetOverridesAsync(string ownerKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ActivityOverride>>([.. ListOf(Overrides, ownerKey)]);

    public Task<ActivityOverride> SaveOverrideAsync(string ownerKey, ActivityOverride change, CancellationToken cancellationToken = default)
    {
        if (SaveError is { } error)
        {
            return Task.FromException<ActivityOverride>(error);
        }

        var list = ListOf(Overrides, ownerKey);
        var saved = change.Id == 0 ? change with { Id = _nextId++ } : change;
        list.RemoveAll(o => o.Id == saved.Id);
        list.Add(saved);
        return Task.FromResult(saved);
    }

    public Task RemoveOverrideAsync(string ownerKey, long id, CancellationToken cancellationToken = default)
    {
        ListOf(Overrides, ownerKey).RemoveAll(o => o.Id == id);
        return Task.CompletedTask;
    }

    private static List<T> ListOf<T>(Dictionary<string, List<T>> lists, string ownerKey)
    {
        if (!lists.TryGetValue(ownerKey, out var list))
        {
            lists[ownerKey] = list = [];
        }

        return list;
    }
}

// Katalog sal z USOS bez sieci: jeden wydział, jeden budynek, dwie sale; Error – brak sieci.
internal sealed class FakePlacesSource : IUsosPlacesSource
{
    public static readonly Faculty Automatyka = new("RAU", new LocalizedText("Wydział Automatyki", "Faculty of Automatic Control"));

    public static readonly Building Aei = new("BU/0022", new LocalizedText("Budynek AEI", "AEI building"), ["RAU"]);

    public Exception? Error { get; set; }

    public int Calls { get; private set; }

    public Task<IReadOnlyList<Faculty>> GetFacultiesAsync(CancellationToken cancellationToken = default)
    {
        Calls++;
        return Error is { } error ? Task.FromException<IReadOnlyList<Faculty>>(error) : Task.FromResult<IReadOnlyList<Faculty>>([Automatyka]);
    }

    public Task<IReadOnlyList<Building>> GetBuildingsAsync(IReadOnlyList<string> facultyIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Building>>([Aei]);

    public Task<IReadOnlyList<Room>> GetRoomsAsync(IReadOnlyList<string> buildingIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Room>>([new Room("1", "334", "BU/0022", 60), new Room("2", "335", "BU/0022", 30)]);
}

// Katalog sal w pamięci (jak tabela places_catalog).
internal sealed class FakePlacesRepository : IPlacesCatalogRepository
{
    public Dictionary<string, PlacesCatalog> Catalogs { get; } = new();

    public Task<PlacesCatalog?> GetAsync(string universityId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Catalogs.TryGetValue(universityId, out var catalog) ? catalog : null);

    public Task SaveAsync(string universityId, PlacesCatalog catalog, CancellationToken cancellationToken = default)
    {
        Catalogs[universityId] = catalog;
        return Task.CompletedTask;
    }
}
