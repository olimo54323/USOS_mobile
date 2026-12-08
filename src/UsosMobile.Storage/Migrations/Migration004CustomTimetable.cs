using SQLite;

namespace UsosMobile.Storage.Migrations;

/// <summary>
/// Zajęcia własne (<c>custom_activities</c>) i zmiany terminów (<c>activity_overrides</c>): wiersz na element
/// z właścicielem i treścią w JSON (<c>payload</c>), jak tygodnie planu – nowe pola modelu nie wymagają migracji.
/// Reguły ukrycia dostają kolumnę <c>custom_activity_id</c> (ukrywanie zajęć własnych).
/// </summary>
public sealed class Migration004CustomTimetable : IMigration
{
    /// <inheritdoc />
    public int Version => 4;

    /// <inheritdoc />
    public string Description => "Zajęcia własne, zmiany terminów i ukrywanie zajęć własnych";

    /// <inheritdoc />
    public void Apply(SQLiteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE custom_activities (
                id               INTEGER PRIMARY KEY AUTOINCREMENT,
                owner_key        TEXT NOT NULL,
                created_at       TEXT NOT NULL,
                format_version   INTEGER NOT NULL,
                payload          TEXT NOT NULL
            )
            """);
        connection.Execute("CREATE INDEX ix_custom_activities_owner ON custom_activities (owner_key)");

        connection.Execute(
            """
            CREATE TABLE activity_overrides (
                id                 INTEGER PRIMARY KEY AUTOINCREMENT,
                owner_key          TEXT NOT NULL,
                custom_activity_id INTEGER,
                created_at         TEXT NOT NULL,
                format_version     INTEGER NOT NULL,
                payload            TEXT NOT NULL
            )
            """);
        connection.Execute("CREATE INDEX ix_activity_overrides_owner ON activity_overrides (owner_key)");

        connection.Execute("ALTER TABLE hide_rules ADD COLUMN custom_activity_id INTEGER");
    }
}
