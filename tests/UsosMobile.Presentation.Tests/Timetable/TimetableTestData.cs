using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;

namespace UsosMobile.Presentation.Tests.Timetable;

// Zajęcia do testów planu: domyślnie wykład w grupie 1, sala 427 w BU/0022.
internal static class TimetableTestData
{
    public static TimetableActivity Activity(
        DateTime start,
        DateTime end,
        string classTypeId = "WYK",
        ActivityFrequency frequency = ActivityFrequency.EveryWeek,
        string course = "Platforma .NET") =>
        new(ActivityKind.ClassGroup, start, end, new LocalizedText($"{course} - zajęcia", $"{course} - class"))
        {
            CourseId = "RIA-2-PNET",
            CourseName = new LocalizedText(course, course + " (EN)"),
            ClassTypeId = classTypeId,
            UnitId = "100",
            GroupNumber = "1",
            BuildingId = "BU/0022",
            RoomNumber = "427",
            Frequency = frequency,
        };

    public static TimetableActivity At(int year, int month, int day, int startHour, int startMinute, int endHour, int endMinute, string classTypeId = "WYK") =>
        Activity(
            new DateTime(year, month, day, startHour, startMinute, 0),
            new DateTime(year, month, day, endHour, endMinute, 0),
            classTypeId);
}

// Plan „najpierw cache” bez bazy i sieci: tygodnie w słowniku, odświeżenie zwraca Fresh albo rzuca błąd.
internal sealed class FakeTimetableRepository : ITimetableRepository
{
    public Dictionary<DateOnly, CachedWeek> Cached { get; } = new();

    // Plan, który „przychodzi z USOS” dla danego tygodnia (brak wpisu = pusty tydzień).
    public Dictionary<DateOnly, IReadOnlyList<TimetableActivity>> Usos { get; } = new();

    public DateTimeOffset Now { get; set; } = new(2026, 10, 7, 8, 0, 0, TimeSpan.Zero);

    public Exception? RefreshError { get; set; }

    // Gdy ustawione – odświeżenie czeka, aż test zakończy to zadanie.
    public TaskCompletionSource? RefreshGate { get; set; }

    public List<DateOnly> Refreshes { get; } = [];

    public Task<CachedWeek?> GetCachedWeekAsync(DateOnly monday, CancellationToken cancellationToken = default) =>
        Task.FromResult(Cached.TryGetValue(WeekStart.Of(monday), out var week) ? week : null);

    public async Task<CachedWeek> RefreshWeekAsync(DateOnly monday, CancellationToken cancellationToken = default)
    {
        var weekStart = WeekStart.Of(monday);
        Refreshes.Add(weekStart);

        if (RefreshGate is { } gate)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        if (RefreshError is { } error)
        {
            throw error;
        }

        var week = new CachedWeek(weekStart, Now, Usos.TryGetValue(weekStart, out var activities) ? activities : []);
        Cached[weekStart] = week;
        return week;
    }

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        Cached.Clear();
        return Task.CompletedTask;
    }
}

// Reguły ukrycia w pamięci z numeracją jak w bazie; AddError – błąd zapisu.
internal sealed class FakeHideRuleRepository : IHideRuleRepository
{
    private long _nextId = 1;

    public Dictionary<string, List<HideRule>> Rules { get; } = new();

    public Exception? AddError { get; set; }

    public Task<IReadOnlyList<HideRule>> GetAsync(string ownerKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<HideRule>>(Rules.TryGetValue(ownerKey, out var rules) ? [.. rules] : []);

    public Task<HideRule> AddAsync(string ownerKey, HideRule rule, CancellationToken cancellationToken = default)
    {
        if (AddError is { } error)
        {
            return Task.FromException<HideRule>(error);
        }

        var saved = rule with { Id = _nextId++ };
        if (!Rules.TryGetValue(ownerKey, out var rules))
        {
            Rules[ownerKey] = rules = [];
        }

        rules.Add(saved);
        return Task.FromResult(saved);
    }

    public Task RemoveAsync(string ownerKey, long id, CancellationToken cancellationToken = default)
    {
        if (Rules.TryGetValue(ownerKey, out var rules))
        {
            rules.RemoveAll(r => r.Id == id);
        }

        return Task.CompletedTask;
    }
}

// Zegar ustawiany przez test; strefa lokalna = UTC.
internal sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => Now;
}
