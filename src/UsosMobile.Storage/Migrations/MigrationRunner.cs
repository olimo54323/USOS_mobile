using SQLite;

namespace UsosMobile.Storage.Migrations;

/// <summary>
/// Doprowadza schemat bazy do najnowszej wersji: wykonuje po kolei migracje, których jeszcze nie było.
/// </summary>
/// <remarks>
/// <para>
/// Wykonane migracje są zapisane w tabeli <c>schema_version</c> (wersja, opis, czas UTC).
/// Każda migracja razem ze swoim wpisem idzie w jednej transakcji: błąd wycofuje ją w całości
/// i baza zostaje w poprzedniej wersji.
/// </para>
/// <para>
/// Numerację sprawdza już konstruktor (wzorzec jak w <c>ModuleCatalog</c>), więc błędna lista
/// migracji wychodzi w testach i przy starcie, a nie przy pierwszym zapytaniu do bazy.
/// </para>
/// </remarks>
public sealed class MigrationRunner
{
    private const string CreateVersionTableSql =
        """
        CREATE TABLE IF NOT EXISTS schema_version (
            version     INTEGER PRIMARY KEY NOT NULL,
            description TEXT NOT NULL,
            applied_at  TEXT NOT NULL
        )
        """;

    private readonly IReadOnlyList<IMigration> _migrations;
    private readonly TimeProvider _time;

    /// <summary>Tworzy runner i sprawdza numerację migracji.</summary>
    /// <param name="migrations">Migracje w dowolnej kolejności; wersje muszą tworzyć ciąg 1, 2, … N.</param>
    /// <param name="time">Źródło czasu dla kolumny <c>applied_at</c>; domyślnie zegar systemowy.</param>
    /// <exception cref="InvalidOperationException">Numeracja jest błędna; komunikat wymienia wszystkie problemy.</exception>
    public MigrationRunner(IEnumerable<IMigration> migrations, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(migrations);

        var list = migrations.ToList();
        var errors = Validate(list);
        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Błędna lista migracji:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        }

        _migrations = list.OrderBy(m => m.Version).ToList();
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Najnowsza wersja schematu znana tej wersji aplikacji.</summary>
    public int LatestVersion => _migrations[^1].Version;

    /// <summary>Wykonuje brakujące migracje.</summary>
    /// <param name="connection">Połączenie z bazą.</param>
    /// <param name="cancellationToken">Sprawdzany przed każdą migracją; rozpoczętej migracji nie przerywa.</param>
    /// <exception cref="InvalidOperationException">Baza ma nowszą wersję niż ta aplikacja (np. po cofnięciu wersji).</exception>
    public async Task RunAsync(SQLiteAsyncConnection connection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);

        await connection.ExecuteAsync(CreateVersionTableSql).ConfigureAwait(false);
        var current = await GetVersionAsync(connection).ConfigureAwait(false);

        // Starsza aplikacja nie zna nowszego schematu; praca na nim mogłaby uszkodzić dane.
        if (current > LatestVersion)
        {
            throw new InvalidOperationException(
                $"Baza ma wersję schematu {current}, a aplikacja zna najwyżej {LatestVersion}.");
        }

        foreach (var migration in _migrations.Where(m => m.Version > current))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var appliedAt = _time.GetUtcNow().ToString("O");
            await connection.RunInTransactionAsync(c =>
            {
                migration.Apply(c);
                c.Execute(
                    "INSERT INTO schema_version (version, description, applied_at) VALUES (?, ?, ?)",
                    migration.Version, migration.Description, appliedAt);
            }).ConfigureAwait(false);
        }
    }

    /// <summary>Bieżąca wersja schematu bazy; 0, gdy nie wykonano jeszcze żadnej migracji.</summary>
    /// <param name="connection">Połączenie z bazą, w której istnieje już tabela <c>schema_version</c>.</param>
    public static Task<int> GetVersionAsync(SQLiteAsyncConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        return connection.ExecuteScalarAsync<int>("SELECT COALESCE(MAX(version), 0) FROM schema_version");
    }

    // Zbiera wszystkie problemy naraz, żeby jedna poprawka nie odsłaniała kolejnego błędu.
    private static List<string> Validate(List<IMigration> migrations)
    {
        var errors = new List<string>();

        if (migrations.Count == 0)
        {
            errors.Add("Lista migracji jest pusta (wymagana co najmniej migracja 1).");
            return errors;
        }

        if (migrations.Any(m => m is null))
        {
            errors.Add("Lista migracji zawiera null.");
            return errors;
        }

        foreach (var group in migrations.GroupBy(m => m.Version).Where(g => g.Count() > 1))
        {
            errors.Add($"Powtórzona wersja migracji: {group.Key}.");
        }

        // Wersje 1..N bez przerw: przerwa zwykle znaczy zapomnianą migrację na liście.
        var versions = migrations.Select(m => m.Version).ToHashSet();
        var expected = Enumerable.Range(1, versions.Count);
        if (!versions.SetEquals(expected))
        {
            errors.Add(
                $"Wersje migracji muszą tworzyć ciąg 1–{versions.Count} bez przerw; są: {string.Join(", ", versions.Order())}.");
        }

        return errors;
    }
}
