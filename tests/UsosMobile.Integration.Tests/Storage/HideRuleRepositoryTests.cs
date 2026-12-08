using SQLite;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Storage.Database;
using UsosMobile.Storage.Migrations;
using UsosMobile.Storage.Timetable;

namespace UsosMobile.Integration.Tests.Storage;

// Reguły ukrycia na prawdziwym pliku SQLite.
public sealed class HideRuleRepositoryTests : IAsyncDisposable
{
    private const string Owner = "polsl/1001";

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"usosmobile-test-{Guid.NewGuid():N}.db3");
    private readonly AppDatabase _database;
    private readonly HideRuleRepository _repository;

    public HideRuleRepositoryTests()
    {
        _database = new AppDatabase(_path, new MigrationRunner(StorageMigrations.All));
        _repository = new HideRuleRepository(_database);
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

    private static HideRule FullRule() => new(HideTarget.Group)
    {
        Kind = ActivityKind.ClassGroupConfirmed,
        Start = new DateTime(2026, 12, 9, 10, 15, 0),
        UnitId = "201",
        GroupNumber = "3",
        CourseId = "OR2",
        ClassTypeId = "LAB",
        Title = new LocalizedText("Obliczenia równoległe II", "Parallel computing II"),
        ClassTypeName = new LocalizedText("Laboratorium", "Laboratory"),
        From = new DateOnly(2026, 12, 9),
        To = new DateOnly(2027, 1, 31),
        Parity = ParityFilter.Even,
        CreatedAt = new DateTimeOffset(2026, 12, 8, 20, 0, 0, TimeSpan.FromHours(1)),
    };

    [Fact]
    public async Task ZapisIOdczyt_WszystkiePola()
    {
        var saved = await _repository.AddAsync(Owner, FullRule(), Ct);

        Assert.True(saved.Id > 0);
        Assert.Equal(saved, Assert.Single(await _repository.GetAsync(Owner, Ct)));
    }

    [Fact]
    public async Task ZapisIOdczyt_PustePolaOpcjonalne()
    {
        var rule = new HideRule(HideTarget.Course) { CourseId = "OR2", Title = new LocalizedText("Przedmiot", ""), CreatedAt = DateTimeOffset.UnixEpoch };

        var saved = await _repository.AddAsync(Owner, rule, Ct);

        var read = Assert.Single(await _repository.GetAsync(Owner, Ct));
        Assert.Equal(saved, read);
        Assert.Null(read.From);
        Assert.Null(read.To);
        Assert.Null(read.ClassTypeName);
    }

    [Fact]
    public async Task Wlasciciele_Rozdzieleni_UsuniecieTylkoWlasnej()
    {
        var mine = await _repository.AddAsync(Owner, FullRule(), Ct);
        var other = await _repository.AddAsync("polsl/2002", FullRule(), Ct);

        await _repository.RemoveAsync(Owner, other.Id, Ct);
        Assert.Single(await _repository.GetAsync("polsl/2002", Ct));

        await _repository.RemoveAsync(Owner, mine.Id, Ct);
        Assert.Empty(await _repository.GetAsync(Owner, Ct));
    }

    [Fact]
    public async Task Kolejnosc_OdNajstarszej()
    {
        var first = await _repository.AddAsync(Owner, FullRule() with { CourseId = "A" }, Ct);
        var second = await _repository.AddAsync(Owner, FullRule() with { CourseId = "B" }, Ct);

        Assert.Equal(new[] { first.Id, second.Id }, (await _repository.GetAsync(Owner, Ct)).Select(r => r.Id));
    }

    [Fact]
    public async Task NieznanyFormatWiersza_Pomijany()
    {
        await _repository.AddAsync(Owner, FullRule(), Ct);
        await _repository.AddAsync(Owner, FullRule() with { CourseId = "B" }, Ct);

        var connection = new SQLiteAsyncConnection(_path);
        try
        {
            await connection.ExecuteAsync("UPDATE hide_rules SET target = 'Semester' WHERE course_id = 'B'");
        }
        finally
        {
            await connection.CloseAsync();
        }

        Assert.Equal("OR2", Assert.Single(await _repository.GetAsync(Owner, Ct)).CourseId);
    }

    [Fact]
    public async Task RegulaZajecWlasnych_IdentyfikatorZapisany()
    {
        var rule = new HideRule(HideTarget.Custom)
        {
            CustomActivityId = 42,
            Title = new LocalizedText("Konsultacje", "Konsultacje"),
            From = new DateOnly(2026, 12, 9),
            Parity = ParityFilter.Odd,
            CreatedAt = DateTimeOffset.UnixEpoch,
        };

        var saved = await _repository.AddAsync(Owner, rule, Ct);

        var read = Assert.Single(await _repository.GetAsync(Owner, Ct));
        Assert.Equal(saved, read);
        Assert.True(read.IsUserAdded);
        Assert.Equal(42, read.CustomActivityId);
    }

    [Fact]
    public async Task BazaWWersji3_MigracjaZachowujeRegulyBezZajecWlasnych()
    {
        // Baza z wersji z regułami ukrycia, ale bez zajęć własnych (migracje 1–3).
        var old = new AppDatabase(_path, new MigrationRunner([new Migration001Initial(), new Migration002TimetableCache(), new Migration003HideRules()]));
        var oldConnection = await old.GetConnectionAsync(Ct);
        await oldConnection.ExecuteAsync(
            """
            INSERT INTO hide_rules (owner_key, target, kind, course_id, title_pl, title_en, parity, created_at)
            VALUES (?, 'Course', 'Unknown', 'OR2', 'Przedmiot', '', 'Any','2026-12-08T20:00:00+01:00')
            """,
            Owner);
        await old.DisposeAsync();

        var read = Assert.Single(await _repository.GetAsync(Owner, Ct));

        Assert.Equal("OR2", read.CourseId);
        Assert.Null(read.CustomActivityId);
        Assert.False(read.IsUserAdded);
    }

    [Fact]
    public async Task BazaWWersji2_MigracjaDoWersji3_CacheZostaje()
    {
        // Baza poprzedniej wersji aplikacji z tygodniem planu w cache.
        var old = new AppDatabase(_path, new MigrationRunner([new Migration001Initial(), new Migration002TimetableCache()]));
        var oldConnection = await old.GetConnectionAsync(Ct);
        await oldConnection.ExecuteAsync(
            "INSERT INTO timetable_weeks (week_start, fetched_at, format_version, payload) VALUES ('2026-12-07', '2026-12-08T08:00:00+00:00', 1, '[]')");
        await old.DisposeAsync();

        await _repository.AddAsync(Owner, FullRule(), Ct);

        var connection = new SQLiteAsyncConnection(_path);
        try
        {
            // Do najnowszej wersji (dalsze migracje też przechodzą).
            Assert.Equal(new MigrationRunner(StorageMigrations.All).LatestVersion, await connection.ExecuteScalarAsync<int>("SELECT MAX(version) FROM schema_version"));
            Assert.Equal(1, await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM timetable_weeks"));
        }
        finally
        {
            await connection.CloseAsync();
        }
    }
}
