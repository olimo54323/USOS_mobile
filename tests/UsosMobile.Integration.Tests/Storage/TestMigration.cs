using SQLite;
using UsosMobile.Storage.Migrations;

namespace UsosMobile.Integration.Tests.Storage;

// Migracja testowa: tworzy tabelę t<wersja> i liczy wywołania; opcjonalnie rzuca wyjątek po utworzeniu tabeli.
internal sealed class TestMigration(int version, bool fail = false) : IMigration
{
    public int Version => version;

    public string Description => $"Test {version}";

    public string TableName => $"t{version}";

    public int ApplyCount { get; private set; }

    public void Apply(SQLiteConnection connection)
    {
        ApplyCount++;
        connection.Execute($"CREATE TABLE {TableName} (id INTEGER PRIMARY KEY)");

        if (fail)
        {
            throw new InvalidOperationException($"Migracja testowa {version} zawiodła.");
        }
    }
}
