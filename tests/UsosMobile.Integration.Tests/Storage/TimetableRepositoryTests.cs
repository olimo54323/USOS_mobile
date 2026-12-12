using SQLite;
using UsosMobile.Api.Client;
using UsosMobile.Api.Configuration;
using UsosMobile.Api.Data;
using UsosMobile.Api.OAuth;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Integration.Tests.Fakes;
using UsosMobile.Storage.Database;
using UsosMobile.Storage.Migrations;
using UsosMobile.Storage.Timetable;

namespace UsosMobile.Integration.Tests.Storage;

// Repozytorium planu na prawdziwym pliku SQLite, z prawdziwymi UsosDataSource i AuthService; USOS jest fałszywy.
public sealed class TimetableRepositoryTests : IAsyncDisposable
{
    private static readonly UsosUniversity Polsl =
        new("polsl", "Politechnika Śląska w Gliwicach", new Uri("https://usosapi.polsl.pl/"), "KLUCZ", "SEKRET");

    private static readonly DateOnly Monday = new(2026, 10, 5);

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"usosmobile-test-{Guid.NewGuid():N}.db3");
    private readonly FakeUsosServer _server = new();
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 10, 6, 8, 0, 0, TimeSpan.Zero));
    private readonly InMemoryTokenStore _tokens = new()
    {
        Stored = new UsosSession("polsl", new AccessToken(FakeUsosServer.AccessToken, FakeUsosServer.AccessSecret)),
    };

    private readonly AuthService _auth;
    private readonly UsosDataSource _usos;
    private readonly AppDatabase _database;

    public TimetableRepositoryTests()
    {
        _auth = new AuthService(_tokens, new UnusedAuthorizationFlow());
        _usos = new UsosDataSource(
            UsosConfiguration.Valid(new UsosOptions([Polsl], Polsl)),
            _auth,
            new SingleHandlerFactory(_server),
            new OAuthSigner(),
            new UsosRequestLimiter());
        _database = new AppDatabase(_path, new MigrationRunner(StorageMigrations.All));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }

    private async Task<TimetableRepository> RepositoryAsync(IUsosDataSource? usos = null)
    {
        await _auth.InitializeAsync();
        return new TimetableRepository(_database, usos ?? _usos, _auth, _time);
    }

    // Osobne połączenie do zmian i sprawdzeń „z boku”, niezależnie od testowanej instancji.
    private async Task<T> InspectAsync<T>(Func<SQLiteAsyncConnection, Task<T>> query)
    {
        var connection = new SQLiteAsyncConnection(_path);
        try
        {
            return await query(connection);
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    [Fact]
    public async Task PustaBaza_BrakCache()
    {
        var repository = await RepositoryAsync();

        Assert.Null(await repository.GetCachedWeekAsync(Monday, Ct));
    }

    [Fact]
    public async Task Odswiezenie_ZapisujeTydzienZeWszystkimiPolami()
    {
        var repository = await RepositoryAsync();

        // Dowolny dzień tygodnia wskazuje ten sam tydzień.
        var refreshed = await repository.RefreshWeekAsync(Monday.AddDays(2), Ct);
        var cached = await repository.GetCachedWeekAsync(Monday.AddDays(6), Ct);

        Assert.NotNull(cached);
        Assert.Equal(Monday, refreshed.Monday);
        Assert.Equal(Monday, cached.Monday);
        Assert.Equal(_time.GetUtcNow(), cached.FetchedAt);
        Assert.Equal(2, cached.Activities.Count);

        // Rekordy porównujemy bez listy prowadzących (lista porównuje się przez referencję), listę osobno.
        string[] none = [];
        for (var i = 0; i < refreshed.Activities.Count; i++)
        {
            Assert.Equal(refreshed.Activities[i] with { LecturerIds = none }, cached.Activities[i] with { LecturerIds = none });
            Assert.Equal(refreshed.Activities[i].LecturerIds, cached.Activities[i].LecturerIds);
        }

        var lecture = cached.Activities[0];
        Assert.Equal(ActivityKind.ClassGroup, lecture.Kind);
        Assert.Equal(new DateTime(2026, 10, 7, 10, 0, 0), lecture.Start);
        Assert.Equal("WYK", lecture.ClassTypeId);
        Assert.Equal("Budynek AEI", lecture.BuildingName?.Get("en"));
        Assert.Equal(new[] { "11111" }, lecture.LecturerIds);
        Assert.Equal(ActivityFrequency.EveryFortnightOdd, cached.Activities[1].Frequency);
    }

    [Fact]
    public async Task Odczyt_DzialaBezSieci()
    {
        var repository = await RepositoryAsync();
        await repository.RefreshWeekAsync(Monday, Ct);
        _server.Offline = true;

        var cached = await repository.GetCachedWeekAsync(Monday, Ct);

        Assert.NotNull(cached);
        Assert.Equal(2, cached.Activities.Count);
    }

    [Fact]
    public async Task BladSieci_ZostawiaZapisanyPlan()
    {
        var repository = await RepositoryAsync();
        var first = await repository.RefreshWeekAsync(Monday, Ct);
        _time.Advance(TimeSpan.FromHours(1));
        _server.Offline = true;

        await Assert.ThrowsAnyAsync<Exception>(() => repository.RefreshWeekAsync(Monday, Ct));

        var cached = await repository.GetCachedWeekAsync(Monday, Ct);
        Assert.NotNull(cached);
        Assert.Equal(first.FetchedAt, cached.FetchedAt);
    }

    [Fact]
    public async Task PonowneOdswiezenie_NadpisujeTenTydzienIZostawiaInne()
    {
        var repository = await RepositoryAsync();
        await repository.RefreshWeekAsync(Monday, Ct);
        await repository.RefreshWeekAsync(Monday.AddDays(7), Ct);
        _time.Advance(TimeSpan.FromHours(1));

        var again = await repository.RefreshWeekAsync(Monday, Ct);

        var cached = await repository.GetCachedWeekAsync(Monday, Ct);
        Assert.NotNull(cached);
        Assert.Equal(again.FetchedAt, cached.FetchedAt);
        Assert.NotNull(await repository.GetCachedWeekAsync(Monday.AddDays(7), Ct));
        Assert.Equal(3, _server.TimetableRequests);
        Assert.Equal(2, await InspectAsync(c => c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM timetable_weeks")));
    }

    [Fact]
    public async Task Wylogowanie_CzyszczeCache()
    {
        var repository = await RepositoryAsync();
        await repository.RefreshWeekAsync(Monday, Ct);

        await _auth.SignOutAsync();

        Assert.Null(await repository.GetCachedWeekAsync(Monday, Ct));
    }

    [Fact]
    public async Task WygasniecieSesji_CzyszczeCache()
    {
        var repository = await RepositoryAsync();
        await repository.RefreshWeekAsync(Monday, Ct);
        _server.RevokeAccessToken();

        // 401 przy kolejnym odświeżeniu kończy sesję (Expired), a to czyści cache.
        await Assert.ThrowsAsync<UsosApiException>(() => repository.RefreshWeekAsync(Monday.AddDays(7), Ct));

        Assert.False(_auth.IsSignedIn);
        Assert.Null(await repository.GetCachedWeekAsync(Monday, Ct));
    }

    [Fact]
    public async Task WylogowanieWTrakcieOdswiezenia_WynikNieTrafiaDoBazy()
    {
        var gated = new GatedUsosDataSource();
        var repository = await RepositoryAsync(gated);

        var refresh = repository.RefreshWeekAsync(Monday, Ct);
        await _auth.SignOutAsync();
        gated.Release();
        var week = await refresh;

        Assert.Single(week.Activities);
        Assert.Null(await repository.GetCachedWeekAsync(Monday, Ct));
    }

    [Fact]
    public async Task Odswiezenie_UsuwaTygodnieSprzedBiezacegoSemestru()
    {
        var repository = await RepositoryAsync();
        await repository.RefreshWeekAsync(Monday, Ct);

        // Semestr letni 2026/2027 zaczyna się 1.03.2027 – tydzień z października jest już z poprzedniego.
        _time.SetUtcNow(new DateTimeOffset(2027, 3, 10, 8, 0, 0, TimeSpan.Zero));
        await repository.RefreshWeekAsync(new DateOnly(2027, 3, 8), Ct);

        Assert.Null(await repository.GetCachedWeekAsync(Monday, Ct));
        Assert.NotNull(await repository.GetCachedWeekAsync(new DateOnly(2027, 3, 8), Ct));
    }

    [Theory]
    [InlineData("format_version = 99")]
    [InlineData("payload = 'zepsuty JSON'")]
    public async Task NieznanyLubUszkodzonyWpis_TraktowanyJakBrakCache(string change)
    {
        var repository = await RepositoryAsync();
        await repository.RefreshWeekAsync(Monday, Ct);

        await InspectAsync(c => c.ExecuteAsync($"UPDATE timetable_weeks SET {change}"));

        Assert.Null(await repository.GetCachedWeekAsync(Monday, Ct));
    }

    [Fact]
    public async Task BazaWWersji1_MigracjaDoWersji2()
    {
        // Baza z poprzedniej wersji aplikacji: tylko migracja 1.
        var old = new AppDatabase(_path, new MigrationRunner([new Migration001Initial()]));
        await old.GetConnectionAsync(Ct);
        await old.DisposeAsync();

        var repository = await RepositoryAsync();
        await repository.RefreshWeekAsync(Monday, Ct);

        // Do najnowszej wersji (dalsze migracje też przechodzą), a tabela cache z wersji 2 działa.
        Assert.Equal(
            new MigrationRunner(StorageMigrations.All).LatestVersion,
            await InspectAsync(c => c.ExecuteScalarAsync<int>("SELECT MAX(version) FROM schema_version")));
        Assert.NotNull(await repository.GetCachedWeekAsync(Monday, Ct));
    }

    // Zegar ustawiany przez test; strefa lokalna = UTC, żeby „dziś” nie zależało od maszyny.
    private sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;

        public void SetUtcNow(DateTimeOffset now) => _now = now;
    }

    // Plan z USOS, który przychodzi dopiero po Release() – pozwala wylogować się w trakcie odświeżania.
    private sealed class GatedUsosDataSource : IUsosDataSource
    {
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => _gate.SetResult();

        public async Task<IReadOnlyList<TimetableActivity>> GetStudentTimetableAsync(
            DateOnly start,
            int days,
            CancellationToken cancellationToken = default)
        {
            await _gate.Task;
            return [new TimetableActivity(ActivityKind.ClassGroup, new DateTime(2026, 10, 7, 10, 0, 0), new DateTime(2026, 10, 7, 11, 30, 0), new LocalizedText("Wykład", "Lecture"))];
        }

        public Task<UserProfile> GetCurrentUserAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Niepotrzebne w teście.");

        public Task<IReadOnlyList<AcademicTerm>> GetTermsAsync(bool activeOnly, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Niepotrzebne w teście.");

        public Task<IReadOnlyList<UserCourse>> GetUserCoursesAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Niepotrzebne w teście.");

        public Task<Uri> GetTimetableShareUrlAsync(string language, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Niepotrzebne w teście.");
    }
}
