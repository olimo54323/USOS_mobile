using SQLite;
using UsosMobile.Storage.Database;
using UsosMobile.Storage.Migrations;

namespace UsosMobile.Integration.Tests.Storage;

// Każdy test na własnym pliku w katalogu tymczasowym; plik jest usuwany po teście.
public sealed class AppDatabaseTests : IAsyncDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"usosmobile-test-{Guid.NewGuid():N}.db3");
    private readonly List<AppDatabase> _databases = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var database in _databases)
        {
            await database.DisposeAsync();
        }

        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }

    private AppDatabase Open(params IMigration[] migrations)
    {
        var database = new AppDatabase(_path, new MigrationRunner(migrations));
        _databases.Add(database);
        return database;
    }

    // Osobne połączenie do sprawdzania stanu pliku niezależnie od testowanej instancji.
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

    private Task<int> VersionAsync() =>
        InspectAsync(c => c.ExecuteScalarAsync<int>("SELECT COALESCE(MAX(version), 0) FROM schema_version"));

    private Task<bool> TableExistsAsync(string name) =>
        InspectAsync(async c =>
            await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = ?", name) == 1);

    [Fact]
    public async Task EmptyDatabase_AppliesAllMigrationsInOrder()
    {
        var m1 = new TestMigration(1);
        var m2 = new TestMigration(2);

        await Open(m2, m1).GetConnectionAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, await VersionAsync());
        Assert.True(await TableExistsAsync(m1.TableName));
        Assert.True(await TableExistsAsync(m2.TableName));
        var descriptions = await InspectAsync(c =>
            c.QueryScalarsAsync<string>("SELECT description FROM schema_version ORDER BY version"));
        Assert.Equal(new[] { "Test 1", "Test 2" }, descriptions);
    }

    [Fact]
    public async Task SecondCall_DoesNotRunMigrationsAgain()
    {
        var m1 = new TestMigration(1);
        var database = Open(m1);

        var first = await database.GetConnectionAsync(TestContext.Current.CancellationToken);
        var second = await database.GetConnectionAsync(TestContext.Current.CancellationToken);

        Assert.Same(first, second);
        Assert.Equal(1, m1.ApplyCount);
    }

    // „Ponowne uruchomienie aplikacji”: nowa instancja na tym samym pliku.
    [Fact]
    public async Task Reopen_AppliesOnlyMissingMigrations()
    {
        var old1 = new TestMigration(1);
        var oldDatabase = Open(old1);
        await oldDatabase.GetConnectionAsync(TestContext.Current.CancellationToken);
        await oldDatabase.DisposeAsync();
        _databases.Remove(oldDatabase);

        var new1 = new TestMigration(1);
        var new2 = new TestMigration(2);
        await Open(new1, new2).GetConnectionAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, old1.ApplyCount);
        Assert.Equal(0, new1.ApplyCount);
        Assert.Equal(1, new2.ApplyCount);
        Assert.Equal(2, await VersionAsync());
    }

    [Fact]
    public async Task FailingMigration_IsRolledBackAndVersionUnchanged()
    {
        var failing = new TestMigration(2, fail: true);
        var database = Open(new TestMigration(1), failing);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => database.GetConnectionAsync(TestContext.Current.CancellationToken));

        Assert.Equal(1, await VersionAsync());
        Assert.False(await TableExistsAsync(failing.TableName));
    }

    // Nieudana inicjalizacja nie jest zapamiętywana: kolejne wywołanie próbuje ponownie.
    [Fact]
    public async Task FailedInitialization_IsRetriedOnNextCall()
    {
        var failing = new TestMigration(1, fail: true);
        var database = Open(failing);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => database.GetConnectionAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => database.GetConnectionAsync(TestContext.Current.CancellationToken));

        Assert.Equal(2, failing.ApplyCount);
    }

    // Po cofnięciu wersji aplikacji: starszy kod nie może pracować na nowszym schemacie.
    [Fact]
    public async Task DatabaseNewerThanApp_Throws()
    {
        var newer = Open(new TestMigration(1), new TestMigration(2));
        await newer.GetConnectionAsync(TestContext.Current.CancellationToken);
        await newer.DisposeAsync();
        _databases.Remove(newer);

        var older = Open(new TestMigration(1));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => older.GetConnectionAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, await VersionAsync());
    }

    [Fact]
    public async Task ParallelFirstCalls_RunMigrationsOnce()
    {
        var m1 = new TestMigration(1);
        var database = Open(m1);

        await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => database.GetConnectionAsync(TestContext.Current.CancellationToken)));

        Assert.Equal(1, m1.ApplyCount);
        Assert.Equal(1, await VersionAsync());
    }

    [Fact]
    public async Task CancelledBeforeStart_DoesNotMigrate()
    {
        var m1 = new TestMigration(1);
        var database = Open(m1);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => database.GetConnectionAsync(new CancellationToken(canceled: true)));

        Assert.Equal(0, m1.ApplyCount);
    }

    // Migracje aplikacji na świeżej bazie.
    [Fact]
    public async Task StorageMigrations_OnFreshDatabase_ReachLatestVersion()
    {
        var runner = new MigrationRunner(StorageMigrations.All);
        var database = new AppDatabase(_path, runner);
        _databases.Add(database);

        await database.GetConnectionAsync(TestContext.Current.CancellationToken);

        Assert.Equal(runner.LatestVersion, await VersionAsync());
    }
}
