using System.Globalization;
using System.Text.Json;
using SQLite;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Storage.Database;

namespace UsosMobile.Storage.Timetable;

/// <summary>
/// Plan zajęć „najpierw cache”: tygodnie z USOS zapisane w tabeli <c>timetable_weeks</c>
/// (<see cref="Migrations.Migration002TimetableCache"/>).
/// </summary>
/// <remarks>
/// <para>Wylogowanie i wygaśnięcie sesji czyszczą cache (zdarzenie <see cref="AuthService.StateChanged"/>).
/// Odświeżenie trwające w chwili wylogowania nie zapisuje wyniku, więc plan poprzedniej osoby nie wraca
/// do bazy po czyszczeniu.</para>
/// <para>Odświeżenie usuwa też tygodnie sprzed bieżącego semestru, żeby baza nie rosła bez końca.</para>
/// </remarks>
public sealed class TimetableRepository : ITimetableRepository
{
    /// <summary>Wersja formatu kolumny <c>payload</c>; wpis w innej wersji jest traktowany jak brak cache.</summary>
    internal const int FormatVersion = 1;

    private const int DaysPerWeek = 7;
    private const string WeekKeyFormat = "yyyy-MM-dd";

    private readonly AppDatabase _database;
    private readonly IUsosDataSource _usos;
    private readonly AuthService _auth;
    private readonly TimeProvider _time;

    // Zapis tygodnia i czyszczenie nie mogą się przeplatać (patrz RefreshWeekAsync).
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    // Rośnie przy każdej utracie sesji; odświeżenie zapisuje wynik tylko w tej samej „generacji”.
    private int _generation;

    // Czyszczenie po ostatniej utracie sesji; odczyty czekają na nie, zanim sięgną do bazy.
    private Task _clearing = Task.CompletedTask;

    /// <summary>Tworzy repozytorium i zaczyna śledzić logowanie.</summary>
    /// <param name="database">Baza aplikacji.</param>
    /// <param name="usos">Dane z USOS.</param>
    /// <param name="auth">Sesja użytkownika (czyszczenie cache po wylogowaniu i wygaśnięciu).</param>
    /// <param name="time">Zegar; domyślnie systemowy.</param>
    public TimetableRepository(AppDatabase database, IUsosDataSource usos, AuthService auth, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(usos);
        ArgumentNullException.ThrowIfNull(auth);

        _database = database;
        _usos = usos;
        _auth = auth;
        _time = time ?? TimeProvider.System;

        // Repozytorium żyje tyle co aplikacja (singleton), więc subskrypcji nie zwalniamy.
        _auth.StateChanged += OnAuthStateChanged;
    }

    /// <inheritdoc />
    public async Task<CachedWeek?> GetCachedWeekAsync(DateOnly monday, CancellationToken cancellationToken = default)
    {
        var weekStart = WeekStart.Of(monday);
        await EnsureClearedAsync(cancellationToken).ConfigureAwait(false);

        var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
        var rows = await connection.QueryAsync<WeekRow>(
            "SELECT week_start, fetched_at, format_version, payload FROM timetable_weeks WHERE week_start = ?",
            Key(weekStart)).ConfigureAwait(false);

        return rows.Count == 1 ? ToWeek(weekStart, rows[0]) : null;
    }

    /// <inheritdoc />
    public async Task<CachedWeek> RefreshWeekAsync(DateOnly monday, CancellationToken cancellationToken = default)
    {
        var weekStart = WeekStart.Of(monday);
        await EnsureClearedAsync(cancellationToken).ConfigureAwait(false);

        var generation = Volatile.Read(ref _generation);
        var activities = await _usos.GetStudentTimetableAsync(weekStart, DaysPerWeek, cancellationToken).ConfigureAwait(false);
        var week = new CachedWeek(weekStart, _time.GetUtcNow(), activities);

        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Sprawdzenie pod blokadą: wylogowanie zwiększa licznik od razu, a jego czyszczenie czeka na tę
            // samą blokadę – więc albo nie zapiszemy, albo czyszczenie przyjdzie po naszym zapisie.
            if (generation != Volatile.Read(ref _generation) || !_auth.IsSignedIn)
            {
                return week;
            }

            var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
            await connection.ExecuteAsync(
                "INSERT OR REPLACE INTO timetable_weeks (week_start, fetched_at, format_version, payload) VALUES (?, ?, ?, ?)",
                Key(weekStart),
                week.FetchedAt.ToString("O", CultureInfo.InvariantCulture),
                FormatVersion,
                JsonSerializer.Serialize(activities.ToList(), TimetableJsonContext.Default.ListTimetableActivity))
                .ConfigureAwait(false);

            var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
            await connection.ExecuteAsync(
                "DELETE FROM timetable_weeks WHERE week_start < ?",
                Key(SemesterCalendar.For(today).FirstWeekMonday)).ConfigureAwait(false);
        }
        finally
        {
            _writeGate.Release();
        }

        return week;
    }

    /// <inheritdoc />
    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
            await connection.ExecuteAsync("DELETE FROM timetable_weeks").ConfigureAwait(false);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    private void OnAuthStateChanged(object? sender, AuthStateChangedEventArgs e)
    {
        if (e.Reason is AuthStateChangeReason.SignedOut or AuthStateChangeReason.Expired)
        {
            // Licznik od razu (synchronicznie), czyszczenie w tle; odczyty poczekają na nie w EnsureClearedAsync.
            Interlocked.Increment(ref _generation);
            Volatile.Write(ref _clearing, ClearAsync(CancellationToken.None));
        }
    }

    private async Task EnsureClearedAsync(CancellationToken cancellationToken)
    {
        var clearing = Volatile.Read(ref _clearing);
        if (clearing.IsCompletedSuccessfully)
        {
            return;
        }

        try
        {
            await clearing.ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Czyszczenie po wylogowaniu się nie udało – ponawiamy, zanim pokażemy cokolwiek z bazy.
            // Błąd ponowienia idzie do wywołującego zamiast cicho zostawić cudzy plan.
            await ClearAsync(cancellationToken).ConfigureAwait(false);
            Volatile.Write(ref _clearing, Task.CompletedTask);
        }
    }

    private static CachedWeek? ToWeek(DateOnly weekStart, WeekRow row)
    {
        if (row.FormatVersion != FormatVersion
            || !DateTimeOffset.TryParse(row.FetchedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var fetchedAt))
        {
            return null;
        }

        try
        {
            var activities = JsonSerializer.Deserialize(row.Payload, TimetableJsonContext.Default.ListTimetableActivity);
            return activities is null ? null : new CachedWeek(weekStart, fetchedAt, activities);
        }
        catch (JsonException)
        {
            // Uszkodzony wpis: lepiej pobrać tydzień jeszcze raz niż zatrzymać ekran.
            return null;
        }
    }

    private static string Key(DateOnly weekStart) => weekStart.ToString(WeekKeyFormat, CultureInfo.InvariantCulture);

    // Wiersz tabeli timetable_weeks (sqlite-net mapuje kolumny po nazwach z atrybutów).
    private sealed class WeekRow
    {
        [Column("week_start")]
        public string WeekStart { get; set; } = "";

        [Column("fetched_at")]
        public string FetchedAt { get; set; } = "";

        [Column("format_version")]
        public int FormatVersion { get; set; }

        [Column("payload")]
        public string Payload { get; set; } = "";
    }
}
