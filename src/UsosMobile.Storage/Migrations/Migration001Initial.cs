using SQLite;

namespace UsosMobile.Storage.Migrations;

/// <summary>
/// Baza początkowa: bez tabel danych. Zaznacza wersję 1, od której liczą się kolejne migracje;
/// tabele z <c>architektura.md</c> §6 dochodzą w etapach, które ich używają.
/// </summary>
public sealed class Migration001Initial : IMigration
{
    /// <inheritdoc />
    public int Version => 1;

    /// <inheritdoc />
    public string Description => "Baza początkowa";

    /// <inheritdoc />
    public void Apply(SQLiteConnection connection)
    {
        // Celowo pusta.
    }
}
