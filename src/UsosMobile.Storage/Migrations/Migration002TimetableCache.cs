using SQLite;

namespace UsosMobile.Storage.Migrations;

/// <summary>
/// Cache planu zajęć: jeden wiersz na tydzień. Zajęcia leżą w kolumnie <c>payload</c> jako JSON, więc nowe
/// pola modelu nie wymagają migracji; <c>format_version</c> pozwala odrzucić wpis w nieznanym formacie.
/// </summary>
public sealed class Migration002TimetableCache : IMigration
{
    /// <inheritdoc />
    public int Version => 2;

    /// <inheritdoc />
    public string Description => "Cache planu zajęć (timetable_weeks)";

    /// <inheritdoc />
    public void Apply(SQLiteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE timetable_weeks (
                week_start     TEXT PRIMARY KEY NOT NULL,
                fetched_at     TEXT NOT NULL,
                format_version INTEGER NOT NULL,
                payload        TEXT NOT NULL
            )
            """);
    }
}
