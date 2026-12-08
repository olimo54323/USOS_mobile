using System.Globalization;
using System.Text.Json;
using SQLite;
using UsosMobile.Core.Timetable;
using UsosMobile.Storage.Database;

namespace UsosMobile.Storage.Timetable;

/// <summary>
/// Zajęcia własne (<c>custom_activities</c>) i zmiany terminów (<c>activity_overrides</c>) –
/// <see cref="Migrations.Migration004CustomTimetable"/>. Treść w JSON, identyfikator i właściciel w kolumnach.
/// Wylogowanie ich nie usuwa – należą do osoby (<c>owner_key</c>), nie do sesji.
/// </summary>
public sealed class CustomTimetableRepository : ICustomTimetableRepository
{
    /// <summary>Wersja formatu kolumny <c>payload</c>; wiersz w innej wersji jest pomijany.</summary>
    internal const int FormatVersion = 1;

    private readonly AppDatabase _database;

    /// <summary>Tworzy repozytorium.</summary>
    /// <param name="database">Baza aplikacji.</param>
    public CustomTimetableRepository(AppDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CustomActivity>> GetActivitiesAsync(string ownerKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerKey);

        var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
        var rows = await connection.QueryAsync<PayloadRow>(
            "SELECT id, format_version, payload FROM custom_activities WHERE owner_key = ? ORDER BY id", ownerKey).ConfigureAwait(false);

        return [.. rows.Select(row => Read(row, CustomTimetableJsonContext.Default.CustomActivity) is { } activity ? activity with { Id = row.Id } : null)
            .OfType<CustomActivity>()];
    }

    /// <inheritdoc />
    public async Task<CustomActivity> SaveActivityAsync(string ownerKey, CustomActivity activity, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerKey);
        ArgumentNullException.ThrowIfNull(activity);

        var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
        var payload = JsonSerializer.Serialize(activity with { Id = 0 }, CustomTimetableJsonContext.Default.CustomActivity);

        if (activity.Id != 0)
        {
            var updated = await connection.ExecuteAsync(
                "UPDATE custom_activities SET format_version = ?, payload = ? WHERE owner_key = ? AND id = ?",
                FormatVersion, payload, ownerKey, activity.Id).ConfigureAwait(false);
            if (updated == 1)
            {
                return activity;
            }
        }

        // RETURNING zamiast last_insert_rowid(): połączenie jest współdzielone, więc inny zapis mógłby wejść pomiędzy.
        var id = await connection.ExecuteScalarAsync<long>(
            "INSERT INTO custom_activities (owner_key, created_at, format_version, payload) VALUES (?, ?, ?, ?) RETURNING id",
            ownerKey,
            activity.CreatedAt.ToString("O", CultureInfo.InvariantCulture),
            FormatVersion,
            payload).ConfigureAwait(false);

        return activity with { Id = id };
    }

    /// <inheritdoc />
    public async Task RemoveActivityAsync(string ownerKey, long id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerKey);

        var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
        await connection.RunInTransactionAsync(transaction =>
        {
            transaction.Execute("DELETE FROM activity_overrides WHERE owner_key = ? AND custom_activity_id = ?", ownerKey, id);
            transaction.Execute("DELETE FROM custom_activities WHERE owner_key = ? AND id = ?", ownerKey, id);
        }).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ActivityOverride>> GetOverridesAsync(string ownerKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerKey);

        var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
        var rows = await connection.QueryAsync<PayloadRow>(
            "SELECT id, format_version, payload FROM activity_overrides WHERE owner_key = ? ORDER BY id", ownerKey).ConfigureAwait(false);

        return [.. rows.Select(row => Read(row, CustomTimetableJsonContext.Default.ActivityOverride) is { } change ? change with { Id = row.Id } : null)
            .OfType<ActivityOverride>()];
    }

    /// <inheritdoc />
    public async Task<ActivityOverride> SaveOverrideAsync(string ownerKey, ActivityOverride change, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerKey);
        ArgumentNullException.ThrowIfNull(change);

        var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
        var payload = JsonSerializer.Serialize(change with { Id = 0 }, CustomTimetableJsonContext.Default.ActivityOverride);

        if (change.Id != 0)
        {
            var updated = await connection.ExecuteAsync(
                "UPDATE activity_overrides SET format_version = ?, payload = ? WHERE owner_key = ? AND id = ?",
                FormatVersion, payload, ownerKey, change.Id).ConfigureAwait(false);
            if (updated == 1)
            {
                return change;
            }
        }

        var id = await connection.ExecuteScalarAsync<long>(
            """
            INSERT INTO activity_overrides (owner_key, custom_activity_id, created_at, format_version, payload)
            VALUES (?, ?, ?, ?, ?)
            RETURNING id
            """,
            ownerKey,
            change.CustomActivityId,
            change.CreatedAt.ToString("O", CultureInfo.InvariantCulture),
            FormatVersion,
            payload).ConfigureAwait(false);

        return change with { Id = id };
    }

    /// <inheritdoc />
    public async Task RemoveOverrideAsync(string ownerKey, long id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerKey);

        var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
        await connection.ExecuteAsync("DELETE FROM activity_overrides WHERE owner_key = ? AND id = ?", ownerKey, id).ConfigureAwait(false);
    }

    // Wiersz w innej wersji formatu albo uszkodzony – pomijany (nie zatrzymuje planu).
    private static T? Read<T>(PayloadRow row, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
        where T : class
    {
        if (row.FormatVersion != FormatVersion)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(row.Payload, type);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Wiersz tabeli z treścią w JSON (sqlite-net mapuje kolumny po nazwach z atrybutów).
    private sealed class PayloadRow
    {
        [Column("id")]
        public long Id { get; set; }

        [Column("format_version")]
        public int FormatVersion { get; set; }

        [Column("payload")]
        public string Payload { get; set; } = "";
    }
}
