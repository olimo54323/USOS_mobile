using SQLite;
using UsosMobile.Core.Places;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Storage.Database;
using UsosMobile.Storage.Migrations;
using UsosMobile.Storage.Places;
using UsosMobile.Storage.Timetable;

namespace UsosMobile.Integration.Tests.Storage;

// Zajęcia własne, zmiany terminów i katalog sal na prawdziwym pliku SQLite.
public sealed class CustomTimetableRepositoryTests : IAsyncDisposable
{
    private const string Owner = "polsl/1001";

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"usosmobile-test-{Guid.NewGuid():N}.db3");
    private readonly AppDatabase _database;
    private readonly CustomTimetableRepository _repository;
    private readonly PlacesCatalogRepository _places;

    public CustomTimetableRepositoryTests()
    {
        _database = new AppDatabase(_path, new MigrationRunner(StorageMigrations.All));
        _repository = new CustomTimetableRepository(_database);
        _places = new PlacesCatalogRepository(_database);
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

    private static CustomActivity FullActivity() =>
        new(new LocalizedText("Zaawansowane bazy danych", "Advanced databases"), CustomActivityType.Test, new RecurrenceRule(RepeatKind.OddWeeks, new DateOnly(2026, 12, 9), new DateOnly(2027, 1, 31)), new TimeOnly(12, 15), new TimeOnly(13, 45))
        {
            CourseId = "RIA-2-ZBD",
            Location = new ActivityLocation(LocationKind.Room)
            {
                BuildingId = "BU/0022",
                BuildingName = new LocalizedText("Budynek AEI", "AEI building"),
                RoomId = "1",
                RoomNumber = "334",
            },
            Note = "Kolokwium z SQL",
            CreatedAt = new DateTimeOffset(2026, 12, 8, 20, 0, 0, TimeSpan.FromHours(1)),
        };

    private static TimetableActivity UsosLecture() =>
        new(ActivityKind.ClassGroup, new DateTime(2026, 12, 9, 10, 0, 0), new DateTime(2026, 12, 9, 11, 30, 0), new LocalizedText("Wykład", "Lecture"))
        {
            CourseId = "OR2",
            CourseName = new LocalizedText("Obliczenia równoległe II", "Parallel computing II"),
            ClassTypeId = "WYK",
            UnitId = "201",
            GroupNumber = "1",
            BuildingId = "BU/0022",
            RoomNumber = "427",
            LecturerIds = ["7", "8"],
            Frequency = ActivityFrequency.EveryWeek,
        };

    private Task<T> InspectAsync<T>(Func<SQLiteAsyncConnection, Task<T>> query) => InspectAsync(_path, query);

    private static async Task<T> InspectAsync<T>(string path, Func<SQLiteAsyncConnection, Task<T>> query)
    {
        var connection = new SQLiteAsyncConnection(path);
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
    public async Task ZajeciaWlasne_ZapisIOdczytWszystkichPol()
    {
        var saved = await _repository.SaveActivityAsync(Owner, FullActivity(), Ct);

        Assert.True(saved.Id > 0);
        Assert.Equal(saved, Assert.Single(await _repository.GetActivitiesAsync(Owner, Ct)));
    }

    [Fact]
    public async Task ZajeciaWlasne_ZdalnieBezPrzedmiotu()
    {
        var activity = FullActivity() with
        {
            CourseId = null,
            Recurrence = new RecurrenceRule(RepeatKind.Once, new DateOnly(2026, 12, 9)),
            Location = new ActivityLocation(LocationKind.Remote) { Text = "https://teams.example/k" },
            Note = null,
        };

        var saved = await _repository.SaveActivityAsync(Owner, activity, Ct);

        var read = Assert.Single(await _repository.GetActivitiesAsync(Owner, Ct));
        Assert.Equal(saved, read);
        Assert.Null(read.Recurrence.Until);
        Assert.Equal(LocationKind.Remote, read.Location.Kind);
    }

    [Fact]
    public async Task ZajeciaWlasne_EdycjaNadpisujeTenSamWiersz()
    {
        var saved = await _repository.SaveActivityAsync(Owner, FullActivity(), Ct);

        var edited = await _repository.SaveActivityAsync(Owner, saved with { Note = "Przełożone" }, Ct);

        Assert.Equal(saved.Id, edited.Id);
        Assert.Equal("Przełożone", Assert.Single(await _repository.GetActivitiesAsync(Owner, Ct)).Note);
    }

    [Fact]
    public async Task ZajeciaWlasne_WlascicieleRozdzieleni()
    {
        var mine = await _repository.SaveActivityAsync(Owner, FullActivity(), Ct);
        var other = await _repository.SaveActivityAsync("polsl/2002", FullActivity(), Ct);

        // Cudzy identyfikator nie nadpisuje ani nie usuwa zajęć innej osoby.
        await _repository.RemoveActivityAsync(Owner, other.Id, Ct);
        var foreign = await _repository.SaveActivityAsync(Owner, FullActivity() with { Id = other.Id, Note = "Cudze" }, Ct);

        Assert.NotEqual(other.Id, foreign.Id);
        Assert.Equal("Kolokwium z SQL", Assert.Single(await _repository.GetActivitiesAsync("polsl/2002", Ct)).Note);
        Assert.Equal(new[] { mine.Id, foreign.Id }, (await _repository.GetActivitiesAsync(Owner, Ct)).Select(a => a.Id));
    }

    [Fact]
    public async Task ZmianaTerminu_ZapisIOdczyt()
    {
        var lecture = UsosLecture();
        var occurrence = ActivityOverride.ForOccurrence(lecture, lecture with { Start = lecture.Start.AddDays(1), End = lecture.End.AddDays(1), Note = "Zamiana" }) with
        {
            CreatedAt = DateTimeOffset.UnixEpoch,
        };
        var group = ActivityOverride.ForGroup(lecture, new TimeOnly(10, 15), new TimeOnly(11, 45), new ActivityLocation(LocationKind.Other) { Text = "Aula" }, "Co dwa tygodnie") with
        {
            CreatedAt = DateTimeOffset.UnixEpoch,
            Weeks = ParityFilter.Even,
        };

        var savedOccurrence = await _repository.SaveOverrideAsync(Owner, occurrence, Ct);
        var savedGroup = await _repository.SaveOverrideAsync(Owner, group, Ct);

        var read = await _repository.GetOverridesAsync(Owner, Ct);
        Assert.Equal(2, read.Count);
        Assert.Equivalent(savedOccurrence, read[0], strict: true);
        Assert.Equivalent(savedGroup, read[1], strict: true);
        Assert.Equal(new[] { "7", "8" }, read[0].Original.LecturerIds);
        Assert.Equal((ParityFilter.Any, ParityFilter.Even), (read[0].Weeks, read[1].Weeks));
    }

    [Fact]
    public async Task ZmianaGrupy_DodawanieBrakujacychTerminow_ZapisIOdczyt()
    {
        var lecture = UsosLecture();
        var group = ActivityOverride.ForGroup(lecture, new TimeOnly(10, 15), new TimeOnly(11, 45), ActivityLocation.None, null) with
        {
            CreatedAt = DateTimeOffset.UnixEpoch,
            Weeks = ParityFilter.Odd,
            FillsGaps = true,
            FillFrom = new DateOnly(2026, 12, 9),
            FillUntil = new DateOnly(2027, 1, 31),
        };

        var saved = await _repository.SaveOverrideAsync(Owner, group, Ct);

        var read = Assert.Single(await _repository.GetOverridesAsync(Owner, Ct));
        Assert.Equivalent(saved, read, strict: true);
        Assert.Equal((true, new DateOnly(2026, 12, 9), new DateOnly(2027, 1, 31)), (read.FillsGaps, read.FillFrom, read.FillUntil));
    }

    [Fact]
    public async Task ZmianaGrupy_ZapisBezPolDodawania_BezDodawania()
    {
        // Zmiana zapisana przed dodaniem brakujących terminów (brak pól w JSON) – tylko istniejące terminy.
        var lecture = UsosLecture();
        var saved = await _repository.SaveOverrideAsync(Owner, ActivityOverride.ForGroup(lecture, new TimeOnly(10, 15), new TimeOnly(11, 45), ActivityLocation.None, null), Ct);
        await InspectAsync(c => c.ExecuteAsync(
            "UPDATE activity_overrides SET payload = replace(replace(replace(payload, ',\"FillsGaps\":false', ''), ',\"FillFrom\":null', ''), ',\"FillUntil\":null', '') WHERE id = ?",
            saved.Id));

        Assert.DoesNotContain("Fill", await InspectAsync(c => c.ExecuteScalarAsync<string>("SELECT payload FROM activity_overrides WHERE id = ?", saved.Id)));
        var read = Assert.Single(await _repository.GetOverridesAsync(Owner, Ct));
        Assert.Equal((false, (DateOnly?)null, (DateOnly?)null), (read.FillsGaps, read.FillFrom, read.FillUntil));
    }

    [Fact]
    public async Task ZmianaTerminu_ZapisBezPolaTygodni_CoTydzien()
    {
        // Zmiana zapisana przed dodaniem tygodni (brak pola w JSON) – zajęcia co tydzień.
        var lecture = UsosLecture();
        var saved = await _repository.SaveOverrideAsync(Owner, ActivityOverride.ForGroup(lecture, new TimeOnly(10, 15), new TimeOnly(11, 45), ActivityLocation.None, null) with { Weeks = ParityFilter.Odd }, Ct);
        await InspectAsync(c => c.ExecuteAsync("UPDATE activity_overrides SET payload = replace(payload, ',\"Weeks\":\"Odd\"', '') WHERE id = ?", saved.Id));

        Assert.DoesNotContain("Weeks", await InspectAsync(c => c.ExecuteScalarAsync<string>("SELECT payload FROM activity_overrides WHERE id = ?", saved.Id)));
        Assert.Equal(ParityFilter.Any, Assert.Single(await _repository.GetOverridesAsync(Owner, Ct)).Weeks);
    }

    [Fact]
    public async Task ZmianaTerminu_EdycjaIUsuniecie()
    {
        var lecture = UsosLecture();
        var saved = await _repository.SaveOverrideAsync(Owner, ActivityOverride.ForOccurrence(lecture, lecture with { Note = "A" }), Ct);

        await _repository.SaveOverrideAsync(Owner, saved with { Replacement = lecture with { Note = "B" } }, Ct);
        Assert.Equal("B", Assert.Single(await _repository.GetOverridesAsync(Owner, Ct)).Replacement!.Note);

        await _repository.RemoveOverrideAsync(Owner, saved.Id, Ct);
        Assert.Empty(await _repository.GetOverridesAsync(Owner, Ct));
    }

    [Fact]
    public async Task UsuniecieZajecWlasnych_UsuwaIchZmianyTerminow()
    {
        var activity = await _repository.SaveActivityAsync(Owner, FullActivity(), Ct);
        var occurrence = activity.ToActivity(new DateOnly(2026, 12, 9));
        await _repository.SaveOverrideAsync(Owner, ActivityOverride.ForOccurrence(occurrence, occurrence with { Note = "Inna sala" }), Ct);
        var lecture = UsosLecture();
        await _repository.SaveOverrideAsync(Owner, ActivityOverride.ForOccurrence(lecture, lecture with { Note = "Zostaje" }), Ct);

        Assert.Equal(1, await InspectAsync(c => c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM activity_overrides WHERE custom_activity_id = ?", activity.Id)));

        await _repository.RemoveActivityAsync(Owner, activity.Id, Ct);

        Assert.Empty(await _repository.GetActivitiesAsync(Owner, Ct));
        Assert.Equal("Zostaje", Assert.Single(await _repository.GetOverridesAsync(Owner, Ct)).Replacement!.Note);
    }

    [Fact]
    public async Task NieznanaWersjaFormatuIUszkodzonyWiersz_Pomijane()
    {
        await _repository.SaveActivityAsync(Owner, FullActivity(), Ct);
        var future = await _repository.SaveActivityAsync(Owner, FullActivity() with { Note = "Z przyszłości" }, Ct);
        var broken = await _repository.SaveActivityAsync(Owner, FullActivity() with { Note = "Uszkodzony" }, Ct);

        await InspectAsync(c => c.ExecuteAsync("UPDATE custom_activities SET format_version = 2 WHERE id = ?", future.Id));
        await InspectAsync(c => c.ExecuteAsync("UPDATE custom_activities SET payload = '{' WHERE id = ?", broken.Id));

        Assert.Equal("Kolokwium z SQL", Assert.Single(await _repository.GetActivitiesAsync(Owner, Ct)).Note);
    }

    [Fact]
    public async Task KatalogSal_ZapisOdczytINadpisanie()
    {
        var catalog = new PlacesCatalog(
            [new Faculty("RAU", new LocalizedText("Wydział Automatyki", "Faculty of Automatic Control"))],
            [new Building("BU/0022", new LocalizedText("Budynek AEI", "AEI building"), ["RAU"])],
            [new Room("1", "334", "BU/0022", 60), new Room("2", "Aula A", "BU/0022", null)],
            new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));

        Assert.Null(await _places.GetAsync("polsl", Ct));

        await _places.SaveAsync("polsl", catalog, Ct);
        Assert.Equivalent(catalog, await _places.GetAsync("polsl", Ct), strict: true);
        Assert.Null(await _places.GetAsync("uw", Ct));

        var newer = catalog with { Rooms = [new Room("3", "101", "BU/0022", 20)], FetchedAt = catalog.FetchedAt.AddDays(31) };
        await _places.SaveAsync("polsl", newer, Ct);

        var read = await _places.GetAsync("polsl", Ct);
        Assert.Equal("101", Assert.Single(read!.Rooms).Number);
        Assert.Equal(newer.FetchedAt, read.FetchedAt);
        Assert.Equal(1, await InspectAsync(c => c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM places_catalog")));
    }

    [Fact]
    public async Task KatalogSal_UszkodzonyWpis_Brak()
    {
        await _places.SaveAsync("polsl", new PlacesCatalog([], [], [], DateTimeOffset.UnixEpoch), Ct);
        await InspectAsync(c => c.ExecuteAsync("UPDATE places_catalog SET payload = 'x'"));

        Assert.Null(await _places.GetAsync("polsl", Ct));
    }

    [Fact]
    public async Task BazaWWersji3_MigracjaDoNajnowszej_ReguleICacheZostaja()
    {
        // Baza poprzedniej wersji aplikacji (migracje 1–3) z tygodniem planu i regułą ukrycia.
        var oldPath = Path.Combine(Path.GetTempPath(), $"usosmobile-test-{Guid.NewGuid():N}.db3");
        try
        {
            var old = new AppDatabase(oldPath, new MigrationRunner([new Migration001Initial(), new Migration002TimetableCache(), new Migration003HideRules()]));
            var oldConnection = await old.GetConnectionAsync(Ct);
            await oldConnection.ExecuteAsync(
                "INSERT INTO timetable_weeks (week_start, fetched_at, format_version, payload) VALUES ('2026-12-07', '2026-12-08T08:00:00+00:00', 1, '[]')");
            await oldConnection.ExecuteAsync(
                """
                INSERT INTO hide_rules (owner_key, target, kind, course_id, title_pl, title_en, parity, created_at)
                VALUES (?, 'Course', 'Unknown', 'OR2', 'Przedmiot', '', 'Any', '2026-12-08T20:00:00+01:00')
                """,
                Owner);
            await old.DisposeAsync();

            var database = new AppDatabase(oldPath, new MigrationRunner(StorageMigrations.All));
            try
            {
                var repository = new CustomTimetableRepository(database);
                var saved = await repository.SaveActivityAsync(Owner, FullActivity(), Ct);
                await new PlacesCatalogRepository(database).SaveAsync("polsl", new PlacesCatalog([], [], [], DateTimeOffset.UnixEpoch), Ct);

                Assert.Equal(saved, Assert.Single(await repository.GetActivitiesAsync(Owner, Ct)));
                Assert.Equal("OR2", Assert.Single(await new HideRuleRepository(database).GetAsync(Owner, Ct)).CourseId);
            }
            finally
            {
                await database.DisposeAsync();
            }

            Assert.Equal(
                new MigrationRunner(StorageMigrations.All).LatestVersion,
                await InspectAsync(oldPath, c => c.ExecuteScalarAsync<int>("SELECT MAX(version) FROM schema_version")));
            Assert.Equal(1, await InspectAsync(oldPath, c => c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM timetable_weeks")));
        }
        finally
        {
            if (File.Exists(oldPath))
            {
                File.Delete(oldPath);
            }
        }
    }
}
