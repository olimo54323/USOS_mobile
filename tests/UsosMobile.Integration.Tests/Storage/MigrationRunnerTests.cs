using UsosMobile.Storage.Migrations;

namespace UsosMobile.Integration.Tests.Storage;

// Walidacja listy migracji w konstruktorze – bez bazy.
public class MigrationRunnerTests
{
    private static TestMigration[] Migrations(params int[] versions) =>
        versions.Select(v => new TestMigration(v)).ToArray();

    [Fact]
    public void Constructor_VersionsInAnyOrder_LatestIsHighest()
    {
        var runner = new MigrationRunner(Migrations(2, 3, 1));

        Assert.Equal(3, runner.LatestVersion);
    }

    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 2 })]
    [InlineData(new[] { 1, 3 })]
    [InlineData(new[] { 0, 1 })]
    [InlineData(new[] { 1, 1, 2 })]
    public void Constructor_InvalidVersions_Throws(int[] versions)
    {
        Assert.Throws<InvalidOperationException>(() => new MigrationRunner(Migrations(versions)));
    }

    [Fact]
    public void Constructor_NullMigration_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => new MigrationRunner([new TestMigration(1), null!]));
    }

    // Lista migracji aplikacji musi przejść walidację – inaczej aplikacja nie wystartuje.
    [Fact]
    public void StorageMigrations_AreValidAndStartAtOne()
    {
        var runner = new MigrationRunner(StorageMigrations.All);

        Assert.Equal(1, StorageMigrations.All[0].Version);
        Assert.Equal(StorageMigrations.All.Count, runner.LatestVersion);
    }
}
