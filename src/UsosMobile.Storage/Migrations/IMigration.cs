using SQLite;

namespace UsosMobile.Storage.Migrations;

/// <summary>
/// Jedna zmiana schematu bazy. Migracje mają wersje 1, 2, 3… i po wydaniu aplikacji już się
/// ich nie zmienia – nowa zmiana schematu to nowa migracja.
/// </summary>
public interface IMigration
{
    /// <summary>Numer wersji schematu po tej migracji (od 1, kolejne bez przerw).</summary>
    int Version { get; }

    /// <summary>Krótki opis zapisywany w tabeli <c>schema_version</c>.</summary>
    string Description { get; }

    /// <summary>Wykonuje zmianę schematu. Wywoływana wewnątrz transakcji – nie otwieraj własnej.</summary>
    /// <param name="connection">Połączenie z otwartą transakcją.</param>
    void Apply(SQLiteConnection connection);
}
