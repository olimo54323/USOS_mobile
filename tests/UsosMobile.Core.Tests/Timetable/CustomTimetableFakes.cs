using UsosMobile.Core.Places;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Tests.Timetable;

// Zajęcia własne do testów: konsultacje w środę 9.12.2026 12:00–13:00, jednorazowo (chyba że podano inaczej).
internal static class CustomTestData
{
    public static readonly DateOnly Monday = new(2026, 12, 7);
    public static readonly DateOnly Wednesday = new(2026, 12, 9);

    public static CustomActivity Consultation(
        RepeatKind repeat = RepeatKind.Once,
        DateOnly? first = null,
        DateOnly? until = null,
        long id = 5) =>
        new(new LocalizedText("Konsultacje", "Konsultacje"), CustomActivityType.Consultation, new RecurrenceRule(repeat, first ?? Wednesday, until), new TimeOnly(12, 0), new TimeOnly(13, 0))
        {
            Id = id,
        };

    // Tydzień 7.12 nieparzysty, 14.12 parzysty, 21.12 nieparzysty… (wystarczy do testów powtarzania).
    public static WeekParity Parity(DateOnly day) =>
        ((WeekStart.Of(day).DayNumber - Monday.DayNumber) / 7) % 2 == 0 ? WeekParity.Odd : WeekParity.Even;
}

// Zajęcia własne i zmiany w pamięci z numeracją jak w bazie.
internal sealed class InMemoryCustomTimetableRepository : ICustomTimetableRepository
{
    private long _nextId = 1;

    public Dictionary<string, List<CustomActivity>> Activities { get; } = new();

    public Dictionary<string, List<ActivityOverride>> Overrides { get; } = new();

    public int GetCount { get; private set; }

    public Exception? SaveError { get; set; }

    public Task<IReadOnlyList<CustomActivity>> GetActivitiesAsync(string ownerKey, CancellationToken cancellationToken = default)
    {
        GetCount++;
        return Task.FromResult<IReadOnlyList<CustomActivity>>(Activities.TryGetValue(ownerKey, out var list) ? [.. list] : []);
    }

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
        Task.FromResult<IReadOnlyList<ActivityOverride>>(Overrides.TryGetValue(ownerKey, out var list) ? [.. list] : []);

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

// Wydziały, budynki i sale bez sieci; zapamiętuje zapytania.
internal sealed class FakePlacesSource : IUsosPlacesSource
{
    public List<Faculty> Faculties { get; } = [new("RAU", new LocalizedText("Wydział Automatyki", "Faculty of Automatic Control"))];

    // Budynki według wydziału ("" – zapytanie bez wydziałów).
    public Dictionary<string, List<Building>> Buildings { get; } = new()
    {
        ["RAU"] = [new Building("BU/0022", new LocalizedText("Budynek AEI", "AEI building"), [])],
        [""] = [new Building("BU/0099", new LocalizedText("Budynek X", "Building X"), [])],
    };

    public List<Room> Rooms { get; } =
    [
        new("1", "334", "BU/0022", 60),
        new("2", "427", "BU/0022", 30),
        new("3", "101", "BU/0099", null),
    ];

    public List<string> Calls { get; } = [];

    public Exception? Error { get; set; }

    public Task<IReadOnlyList<Faculty>> GetFacultiesAsync(CancellationToken cancellationToken = default)
    {
        Calls.Add("faculties");
        return Error is { } error ? Task.FromException<IReadOnlyList<Faculty>>(error) : Task.FromResult<IReadOnlyList<Faculty>>([.. Faculties]);
    }

    public Task<IReadOnlyList<Building>> GetBuildingsAsync(IReadOnlyList<string> facultyIds, CancellationToken cancellationToken = default)
    {
        Calls.Add("buildings:" + string.Join('|', facultyIds));
        IReadOnlyList<string> keys = facultyIds.Count == 0 ? [""] : facultyIds;
        IReadOnlyList<Building> result =
        [
            .. keys.SelectMany(key => Buildings.TryGetValue(key, out var list)
                ? list.Select(b => b with { FacultyIds = key.Length == 0 ? [] : [key] })
                : []),
        ];
        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<Room>> GetRoomsAsync(IReadOnlyList<string> buildingIds, CancellationToken cancellationToken = default)
    {
        Calls.Add("rooms:" + string.Join('|', buildingIds));
        return Task.FromResult<IReadOnlyList<Room>>([.. Rooms.Where(r => buildingIds.Contains(r.BuildingId))]);
    }
}

// Katalog sal w pamięci (jak tabela places_catalog).
internal sealed class InMemoryPlacesRepository : IPlacesCatalogRepository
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

// Zegar ustawiany przez test.
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
