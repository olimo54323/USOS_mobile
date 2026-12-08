using SQLite;

namespace UsosMobile.Storage.Migrations;

/// <summary>
/// Reguły ukrycia zajęć: wiersz na regułę, z właścicielem (<c>owner_key</c> = uczelnia/użytkownik). Wartości
/// wyliczeniowe jako tekst (nazwy), daty jako <c>yyyy-MM-dd</c>, czasy jako <c>yyyy-MM-ddTHH:mm:ss</c>.
/// </summary>
public sealed class Migration003HideRules : IMigration
{
    /// <inheritdoc />
    public int Version => 3;

    /// <inheritdoc />
    public string Description => "Reguły ukrycia zajęć (hide_rules)";

    /// <inheritdoc />
    public void Apply(SQLiteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE hide_rules (
                id               INTEGER PRIMARY KEY AUTOINCREMENT,
                owner_key        TEXT NOT NULL,
                target           TEXT NOT NULL,
                kind             TEXT NOT NULL,
                start_time       TEXT,
                unit_id          TEXT,
                group_number     TEXT,
                course_id        TEXT,
                classtype_id     TEXT,
                title_pl         TEXT NOT NULL,
                title_en         TEXT NOT NULL,
                classtype_pl     TEXT,
                classtype_en     TEXT,
                from_date        TEXT,
                to_date          TEXT,
                parity           TEXT NOT NULL,
                created_at       TEXT NOT NULL
            )
            """);
        connection.Execute("CREATE INDEX ix_hide_rules_owner ON hide_rules (owner_key)");
    }
}
