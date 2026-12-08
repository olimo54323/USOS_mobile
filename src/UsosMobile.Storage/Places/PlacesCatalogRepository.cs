using System.Globalization;
using System.Text.Json;
using SQLite;
using UsosMobile.Core.Places;
using UsosMobile.Storage.Database;
using UsosMobile.Storage.Timetable;

namespace UsosMobile.Storage.Places;

/// <summary>
/// Katalog wydziałów, budynków i sal w tabeli <c>places_catalog</c> (<see cref="Migrations.Migration005PlacesCatalog"/>):
/// jeden wiersz na uczelnię. Wylogowanie go nie usuwa – to dane publiczne uczelni, nie osoby.
/// </summary>
public sealed class PlacesCatalogRepository : IPlacesCatalogRepository
{
    /// <summary>Wersja formatu kolumny <c>payload</c>; wpis w innej wersji jest traktowany jak brak katalogu.</summary>
    internal const int FormatVersion = 1;

    private readonly AppDatabase _database;

    /// <summary>Tworzy repozytorium.</summary>
    /// <param name="database">Baza aplikacji.</param>
    public PlacesCatalogRepository(AppDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    /// <inheritdoc />
    public async Task<PlacesCatalog?> GetAsync(string universityId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(universityId);

        var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
        var rows = await connection.QueryAsync<CatalogRow>(
            "SELECT format_version, payload FROM places_catalog WHERE university_id = ?", universityId).ConfigureAwait(false);

        if (rows.Count != 1 || rows[0].FormatVersion != FormatVersion)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(rows[0].Payload, CustomTimetableJsonContext.Default.PlacesCatalog);
        }
        catch (JsonException)
        {
            // Uszkodzony wpis: katalog pobierze się ponownie.
            return null;
        }
    }

    /// <inheritdoc />
    public async Task SaveAsync(string universityId, PlacesCatalog catalog, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(universityId);
        ArgumentNullException.ThrowIfNull(catalog);

        var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
        await connection.ExecuteAsync(
            "INSERT OR REPLACE INTO places_catalog (university_id, fetched_at, format_version, payload) VALUES (?, ?, ?, ?)",
            universityId,
            catalog.FetchedAt.ToString("O", CultureInfo.InvariantCulture),
            FormatVersion,
            JsonSerializer.Serialize(catalog, CustomTimetableJsonContext.Default.PlacesCatalog)).ConfigureAwait(false);
    }

    // Wiersz tabeli places_catalog (sqlite-net mapuje kolumny po nazwach z atrybutów).
    private sealed class CatalogRow
    {
        [Column("format_version")]
        public int FormatVersion { get; set; }

        [Column("payload")]
        public string Payload { get; set; } = "";
    }
}
