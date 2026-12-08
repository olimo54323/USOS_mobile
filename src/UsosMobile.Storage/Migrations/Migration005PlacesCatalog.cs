using SQLite;

namespace UsosMobile.Storage.Migrations;

/// <summary>
/// Katalog wydziałów, budynków i sal (<c>places_catalog</c>): jeden wiersz na uczelnię, treść w JSON – katalog
/// czyta się i zapisuje w całości (pobierany z USOS raz na kilka tygodni).
/// </summary>
public sealed class Migration005PlacesCatalog : IMigration
{
    /// <inheritdoc />
    public int Version => 5;

    /// <inheritdoc />
    public string Description => "Katalog wydziałów, budynków i sal (places_catalog)";

    /// <inheritdoc />
    public void Apply(SQLiteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE places_catalog (
                university_id    TEXT PRIMARY KEY,
                fetched_at       TEXT NOT NULL,
                format_version   INTEGER NOT NULL,
                payload          TEXT NOT NULL
            )
            """);
    }
}
