using System.Collections.Concurrent;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Tests.Auth;
using UsosMobile.Core.Tests.Settings;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using static UsosMobile.Core.Tests.Timetable.HideTestData;

namespace UsosMobile.Core.Tests.Timetable;

// Plan semestru do eksportu: pamięć i USOS, ukryte, zajęcia własne, zmiany, brak sieci – bez bazy i sieci.
public class TimetableExportServiceTests
{
    // „Dziś” = środa 7.10.2026; semestr zimowy 2026/2027 od tygodnia 28.09 (nieparzysty), 5.10 parzysty, 12.10 nieparzysty.
    private static readonly DateTimeOffset Now = new(2026, 10, 7, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Week2 = new(2026, 10, 5);
    private static readonly DateOnly Week3 = new(2026, 10, 12);
    private static readonly Semester Winter = SemesterCalendar.For(new DateOnly(2026, 10, 7));

    private readonly InMemoryTokenStore _tokens = new();
    private readonly WeeksRepository _weeks = new() { Now = Now };
    private readonly AuthService _auth;
    private readonly HideRuleService _hideRules;
    private readonly CustomTimetableService _custom;
    private readonly TimetableExportService _service;

    public TimetableExportServiceTests()
    {
        _auth = new AuthService(_tokens, new FakeAuthorizationFlow());
        var userKey = new CurrentUserKey(_auth, new ProfileUsosDataSource(), new InMemorySettingsStore());
        _hideRules = new HideRuleService(new InMemoryHideRuleRepository(), userKey, _auth);
        _custom = new CustomTimetableService(new InMemoryCustomTimetableRepository(), userKey, _hideRules, _auth);
        _service = new TimetableExportService(_weeks, _custom, _hideRules, new InMemorySettingsStore(), new FixedTimeProvider(Now));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static IReadOnlyList<DateOnly> AllWeeks => TimetableExportService.WeeksOf(Winter);

    private async Task SignInAsync()
    {
        _tokens.Stored = new UsosSession("polsl", new AccessToken("T", "S"));
        await _auth.InitializeAsync();
    }

    private static DateTime At(DateOnly monday, int dayOffset, int hour, int minute = 0) =>
        monday.AddDays(dayOffset).ToDateTime(new TimeOnly(hour, minute));

    private static TimetableActivity Lecture(DateOnly monday) => Class(start: At(monday, 2, 10));

    private static TimetableActivity Lab(DateOnly monday) => Class("LAB", group: "3", unit: "300", start: At(monday, 3, 12));

    [Fact]
    public void Tygodnie_OdPierwszegoPoniedzialkuDoKoncaSemestru()
    {
        Assert.Equal(Winter.FirstWeekMonday, AllWeeks[0]);
        Assert.Equal(new DateOnly(2026, 9, 28), AllWeeks[0]);
        Assert.All(AllWeeks, monday => Assert.Equal(DayOfWeek.Monday, monday.DayOfWeek));
        Assert.True(AllWeeks[^1] <= Winter.LastDay && AllWeeks[^1].AddDays(7) > Winter.LastDay);
        Assert.Equal(AllWeeks.Count, AllWeeks.Distinct().Count());
    }

    [Fact]
    public async Task Semestr_AktualneZPamieciPozostaleZUsos()
    {
        await SignInAsync();
        _weeks.Cached[Week2] = new CachedWeek(Week2, Now, [Lecture(Week2)]);
        _weeks.Usos[Week3] = [Lecture(Week3)];

        var plan = await _service.ComposeSemesterAsync(Winter, cacheOnly: false, cancellationToken: Ct);

        Assert.True(plan.IsComplete);
        Assert.Equal(AllWeeks, plan.Weeks);
        Assert.DoesNotContain(Week2, _weeks.Refreshes);
        Assert.Equal(AllWeeks.Count - 1, _weeks.Refreshes.Count);
        Assert.Equal(new[] { At(Week2, 2, 10), At(Week3, 2, 10) }, plan.Activities.Select(a => a.Activity.Start));
    }

    [Fact]
    public async Task Semestr_NieaktualnyTydzienPobieranyPonownie()
    {
        await SignInAsync();
        _weeks.Cached[Week2] = new CachedWeek(Week2, Now - CachedWeek.RefreshAfter - TimeSpan.FromMinutes(1), []);
        _weeks.Usos[Week2] = [Lecture(Week2)];

        var plan = await _service.ComposeSemesterAsync(Winter, cacheOnly: false, cancellationToken: Ct);

        Assert.Contains(Week2, _weeks.Refreshes);
        Assert.Single(plan.Activities);
    }

    [Fact]
    public async Task Ukryte_PominieteWlasneIZmianyUwzglednione()
    {
        await SignInAsync();
        var lecture = Lecture(Week2);
        var lab = Lab(Week2);
        _weeks.Usos[Week2] = [lecture, lab];
        await _hideRules.AddAsync(HideRule.For(lab, HideTarget.Occurrence), Ct);
        await _custom.SaveActivityAsync(CustomTestData.Consultation(first: Week2.AddDays(4)) with { Id = 0 }, Ct);
        await _custom.SaveOverrideAsync(
            ActivityOverride.ForOccurrence(lecture, lecture with { Start = At(Week2, 3, 8), End = At(Week2, 3, 9, 30) }),
            Ct);

        var plan = await _service.ComposeSemesterAsync(Winter, cacheOnly: false, cancellationToken: Ct);

        Assert.Equal(2, plan.Activities.Count);
        var moved = plan.Activities[0];
        Assert.Equal(At(Week2, 3, 8), moved.Activity.Start);
        Assert.Equal(lecture.Start, moved.Original.Start);
        Assert.NotNull(moved.ModifiedBy);
        Assert.Equal(ActivityKind.Custom, plan.Activities[1].Activity.Kind);
        Assert.Equal(At(Week2, 4, 12), plan.Activities[1].Activity.Start);
        Assert.DoesNotContain(plan.Activities, a => a.Activity.ClassTypeId == "LAB");
    }

    [Fact]
    public async Task ZmianaGrupyCoDwaTygodnie_TylkoTygodnieParzyste()
    {
        await SignInAsync();
        _weeks.Usos[Week2] = [Lab(Week2)];
        _weeks.Usos[Week3] = [Lab(Week3)];
        var change = ActivityOverride.ForGroup(Lab(Week2), new TimeOnly(12, 0), new TimeOnly(13, 30), ActivityLocation.None, null)
            with { Weeks = ParityFilter.Even };
        await _custom.SaveOverrideAsync(change, Ct);

        var plan = await _service.ComposeSemesterAsync(Winter, cacheOnly: false, cancellationToken: Ct);

        var shown = Assert.Single(plan.Activities);
        Assert.Equal(At(Week2, 3, 12), shown.Activity.Start);
    }

    [Fact]
    public async Task BezSieci_TydzienZPamieciPozostaleBrakujace()
    {
        await SignInAsync();
        _weeks.Cached[Week2] = new CachedWeek(Week2, Now.AddDays(-30), [Lecture(Week2)]);
        _weeks.FailAll = true;

        var plan = await _service.ComposeSemesterAsync(Winter, cacheOnly: false, cancellationToken: Ct);

        Assert.Single(plan.Activities);
        Assert.Equal(AllWeeks.Where(w => w != Week2), plan.MissingWeeks);
        Assert.False(plan.IsComplete);
    }

    [Fact]
    public async Task JedenTydzienZBledem_TylkoOnBrakujacy()
    {
        await SignInAsync();
        _weeks.Usos[Week2] = [Lecture(Week2)];
        _weeks.Failing.TryAdd(Week3, true);

        var plan = await _service.ComposeSemesterAsync(Winter, cacheOnly: false, cancellationToken: Ct);

        Assert.Equal(new[] { Week3 }, plan.MissingWeeks);
        Assert.Single(plan.Activities);
    }

    [Fact]
    public async Task BrakujacyTydzien_ZajeciaWlasneZostaja()
    {
        await SignInAsync();
        _weeks.FailAll = true;
        await _custom.SaveActivityAsync(CustomTestData.Consultation(first: Week3.AddDays(2)) with { Id = 0 }, Ct);

        var plan = await _service.ComposeSemesterAsync(Winter, cacheOnly: false, cancellationToken: Ct);

        Assert.Equal(AllWeeks.Count, plan.MissingWeeks.Count);
        Assert.Equal(ActivityKind.Custom, Assert.Single(plan.Activities).Activity.Kind);
    }

    [Fact]
    public async Task TylkoPamiec_BezPobieraniaZUsos()
    {
        await SignInAsync();
        _weeks.Cached[Week2] = new CachedWeek(Week2, Now.AddDays(-30), [Lecture(Week2)]);

        var plan = await _service.ComposeSemesterAsync(Winter, cacheOnly: true, cancellationToken: Ct);

        Assert.Empty(_weeks.Refreshes);
        Assert.Single(plan.Activities);
        Assert.Equal(AllWeeks.Count - 1, plan.MissingWeeks.Count);
    }

    [Fact]
    public async Task OdDnia_TygodnieOdTegoTygodniaIZajeciaOdTegoDnia()
    {
        await SignInAsync();
        var monday = Class(start: At(Week2, 0, 10));
        var wednesday = Lecture(Week2);
        _weeks.Usos[Week2] = [monday, wednesday];
        _weeks.Usos[Week3] = [Lecture(Week3)];
        var from = Week2.AddDays(2);

        var plan = await _service.ComposeSemesterAsync(Winter, cacheOnly: false, from, cancellationToken: Ct);

        Assert.Equal(Week2, plan.Weeks[0]);
        Assert.Equal(AllWeeks.Count - 1, plan.Weeks.Count);
        Assert.DoesNotContain(AllWeeks[0], _weeks.Refreshes);
        Assert.Equal(new[] { wednesday.Start, At(Week3, 2, 10) }, plan.Activities.Select(a => a.Activity.Start));
        Assert.True(plan.IsComplete);
    }

    [Fact]
    public async Task Postep_OdZeraDoWszystkichTygodni()
    {
        await SignInAsync();
        var reports = new List<ExportProgress>();

        await _service.ComposeSemesterAsync(Winter, cacheOnly: false, progress: new SyncProgress(reports.Add), cancellationToken: Ct);

        Assert.Equal(
            Enumerable.Range(0, AllWeeks.Count + 1).Select(done => new ExportProgress(done, AllWeeks.Count)),
            reports);
    }

    [Fact]
    public async Task Pobieranie_NajwyzejCzteryTygodnieNaraz()
    {
        await SignInAsync();
        _weeks.Delay = TimeSpan.FromMilliseconds(20);

        var plan = await _service.ComposeSemesterAsync(Winter, cacheOnly: false, cancellationToken: Ct);

        Assert.True(plan.IsComplete);
        Assert.InRange(_weeks.MaxActive, 1, TimetableExportService.MaxParallelRefreshes);
    }

    [Fact]
    public async Task Anulowanie_PrzerywaEksport()
    {
        await SignInAsync();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _service.ComposeSemesterAsync(Winter, cacheOnly: false, cancellationToken: cancellation.Token));
    }

    // Postęp zapisywany od razu, w wątku zgłoszenia.
    private sealed class SyncProgress(Action<ExportProgress> report) : IProgress<ExportProgress>
    {
        public void Report(ExportProgress value) => report(value);
    }

    // Plan „najpierw cache” w pamięci, bezpieczny dla kilku pobrań naraz.
    private sealed class WeeksRepository : ITimetableRepository
    {
        private int _active;

        public ConcurrentDictionary<DateOnly, CachedWeek> Cached { get; } = new();

        public ConcurrentDictionary<DateOnly, IReadOnlyList<TimetableActivity>> Usos { get; } = new();

        public ConcurrentDictionary<DateOnly, bool> Failing { get; } = new();

        public ConcurrentQueue<DateOnly> Refreshes { get; } = new();

        public DateTimeOffset Now { get; set; }

        public bool FailAll { get; set; }

        public TimeSpan Delay { get; set; }

        public int MaxActive { get; private set; }

        public Task<CachedWeek?> GetCachedWeekAsync(DateOnly monday, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Cached.TryGetValue(WeekStart.Of(monday), out var week) ? week : null);
        }

        public async Task<CachedWeek> RefreshWeekAsync(DateOnly monday, CancellationToken cancellationToken = default)
        {
            var weekStart = WeekStart.Of(monday);
            Refreshes.Enqueue(weekStart);

            var active = Interlocked.Increment(ref _active);
            lock (Refreshes)
            {
                MaxActive = Math.Max(MaxActive, active);
            }

            try
            {
                if (Delay > TimeSpan.Zero)
                {
                    await Task.Delay(Delay, cancellationToken);
                }

                if (FailAll || Failing.ContainsKey(weekStart))
                {
                    throw new HttpRequestException("Brak sieci.");
                }

                var week = new CachedWeek(weekStart, Now, Usos.TryGetValue(weekStart, out var activities) ? activities : []);
                Cached[weekStart] = week;
                return week;
            }
            finally
            {
                Interlocked.Decrement(ref _active);
            }
        }

        public Task ClearAsync(CancellationToken cancellationToken = default)
        {
            Cached.Clear();
            return Task.CompletedTask;
        }
    }
}
