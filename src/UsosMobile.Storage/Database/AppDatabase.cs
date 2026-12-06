using SQLite;
using UsosMobile.Storage.Migrations;

namespace UsosMobile.Storage.Database;

/// <summary>
/// Lokalna baza SQLite aplikacji. Przy pierwszym <see cref="GetConnectionAsync"/> doprowadza
/// schemat do najnowszej wersji; kolejne wywołania od razu zwracają połączenie.
/// </summary>
/// <remarks>
/// Migracje nie biegną przy starcie aplikacji, tylko przy pierwszym użyciu bazy, więc start
/// nie czeka na dysk. Nieudana inicjalizacja nie jest zapamiętywana – następne wywołanie
/// spróbuje ponownie (np. po zwolnieniu miejsca na dysku).
/// </remarks>
public sealed class AppDatabase : IAsyncDisposable
{
    private readonly SQLiteAsyncConnection _connection;
    private readonly MigrationRunner _migrations;
    private readonly SemaphoreSlim _initializationGate = new(1, 1);
    private bool _initialized;

    /// <summary>Tworzy bazę w podanym pliku (plik powstaje przy pierwszym użyciu).</summary>
    /// <param name="path">Pełna ścieżka pliku bazy.</param>
    /// <param name="migrations">Migracje do wykonania przy pierwszym użyciu.</param>
    public AppDatabase(string path, MigrationRunner migrations)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(migrations);

        Path = path;
        _migrations = migrations;
        _connection = new SQLiteAsyncConnection(path);
    }

    /// <summary>Ścieżka pliku bazy.</summary>
    public string Path { get; }

    /// <summary>Połączenie z bazą w najnowszej wersji schematu.</summary>
    /// <param name="cancellationToken">Przerywa oczekiwanie na inicjalizację i dalsze migracje.</param>
    /// <exception cref="InvalidOperationException">Baza ma nowszą wersję niż ta aplikacja.</exception>
    public async Task<SQLiteAsyncConnection> GetConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _initialized))
        {
            return _connection;
        }

        // Równoległe pierwsze wywołania czekają na jedną inicjalizację zamiast uruchamiać migracje dwa razy.
        await _initializationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_initialized)
            {
                await _migrations.RunAsync(_connection, cancellationToken).ConfigureAwait(false);
                Volatile.Write(ref _initialized, true);
            }
        }
        finally
        {
            _initializationGate.Release();
        }

        return _connection;
    }

    /// <summary>Zamyka połączenie (plik bazy można potem usunąć lub przenieść).</summary>
    public async ValueTask DisposeAsync()
    {
        await _connection.CloseAsync().ConfigureAwait(false);
        _initializationGate.Dispose();
    }
}
