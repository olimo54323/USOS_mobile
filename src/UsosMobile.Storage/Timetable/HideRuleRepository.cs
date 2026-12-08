using System.Globalization;
using SQLite;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Storage.Database;

namespace UsosMobile.Storage.Timetable;

/// <summary>
/// Reguły ukrycia w tabeli <c>hide_rules</c> (<see cref="Migrations.Migration003HideRules"/>; kolumna
/// <c>custom_activity_id</c> od <see cref="Migrations.Migration004CustomTimetable"/>). Wylogowanie ich
/// nie usuwa – należą do osoby (<c>owner_key</c>), nie do sesji.
/// </summary>
public sealed class HideRuleRepository : IHideRuleRepository
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string DateTimeFormat = "yyyy-MM-ddTHH:mm:ss";

    private readonly AppDatabase _database;

    /// <summary>Tworzy repozytorium.</summary>
    /// <param name="database">Baza aplikacji.</param>
    public HideRuleRepository(AppDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<HideRule>> GetAsync(string ownerKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerKey);

        var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
        var rows = await connection.QueryAsync<RuleRow>(
            "SELECT * FROM hide_rules WHERE owner_key = ? ORDER BY id", ownerKey).ConfigureAwait(false);

        // Wiersz w nieznanym formacie (np. z nowszej wersji aplikacji) jest pomijany, a nie zatrzymuje planu.
        return [.. rows.Select(ToRule).OfType<HideRule>()];
    }

    /// <inheritdoc />
    public async Task<HideRule> AddAsync(string ownerKey, HideRule rule, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerKey);
        ArgumentNullException.ThrowIfNull(rule);

        var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);

        // RETURNING zamiast last_insert_rowid(): połączenie jest współdzielone, więc inny zapis mógłby wejść pomiędzy.
        var id = await connection.ExecuteScalarAsync<long>(
            """
            INSERT INTO hide_rules (owner_key, target, kind, start_time, unit_id, group_number, course_id, classtype_id,
                                    title_pl, title_en, classtype_pl, classtype_en, from_date, to_date, parity, created_at,
                                    custom_activity_id)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            RETURNING id
            """,
            ownerKey,
            rule.Target.ToString(),
            rule.Kind.ToString(),
            rule.Start?.ToString(DateTimeFormat, CultureInfo.InvariantCulture),
            rule.UnitId,
            rule.GroupNumber,
            rule.CourseId,
            rule.ClassTypeId,
            rule.Title.Pl,
            rule.Title.En,
            rule.ClassTypeName?.Pl,
            rule.ClassTypeName?.En,
            rule.From?.ToString(DateFormat, CultureInfo.InvariantCulture),
            rule.To?.ToString(DateFormat, CultureInfo.InvariantCulture),
            rule.Parity.ToString(),
            rule.CreatedAt.ToString("O", CultureInfo.InvariantCulture),
            rule.CustomActivityId).ConfigureAwait(false);

        return rule with { Id = id };
    }

    /// <inheritdoc />
    public async Task RemoveAsync(string ownerKey, long id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerKey);

        var connection = await _database.GetConnectionAsync(cancellationToken).ConfigureAwait(false);
        await connection.ExecuteAsync("DELETE FROM hide_rules WHERE owner_key = ? AND id = ?", ownerKey, id).ConfigureAwait(false);
    }

    private static HideRule? ToRule(RuleRow row)
    {
        if (!Enum.TryParse<HideTarget>(row.Target, out var target)
            || !Enum.TryParse<ActivityKind>(row.Kind, out var kind)
            || !Enum.TryParse<ParityFilter>(row.Parity, out var parity)
            || !TryDateTime(row.StartTime, out var start)
            || !TryDate(row.FromDate, out var from)
            || !TryDate(row.ToDate, out var to)
            || !DateTimeOffset.TryParse(row.CreatedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var createdAt))
        {
            return null;
        }

        return new HideRule(target)
        {
            Id = row.Id,
            Kind = kind,
            Start = start,
            UnitId = row.UnitId,
            GroupNumber = row.GroupNumber,
            CourseId = row.CourseId,
            ClassTypeId = row.ClassTypeId,
            Title = new LocalizedText(row.TitlePl, row.TitleEn),
            ClassTypeName = row.ClassTypePl is null && row.ClassTypeEn is null
                ? null
                : new LocalizedText(row.ClassTypePl ?? "", row.ClassTypeEn ?? ""),
            From = from,
            To = to,
            Parity = parity,
            CreatedAt = createdAt,
            CustomActivityId = row.CustomActivityId,
        };
    }

    // Brak wartości to poprawny wynik (null); błędny tekst – wiersz do pominięcia.
    private static bool TryDate(string? text, out DateOnly? value)
    {
        value = null;
        if (text is null)
        {
            return true;
        }

        if (DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            value = parsed;
            return true;
        }

        return false;
    }

    private static bool TryDateTime(string? text, out DateTime? value)
    {
        value = null;
        if (text is null)
        {
            return true;
        }

        if (DateTime.TryParseExact(text, DateTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            value = parsed;
            return true;
        }

        return false;
    }

    // Wiersz tabeli hide_rules (sqlite-net mapuje kolumny po nazwach z atrybutów).
    private sealed class RuleRow
    {
        [Column("id")]
        public long Id { get; set; }

        [Column("owner_key")]
        public string OwnerKey { get; set; } = "";

        [Column("target")]
        public string Target { get; set; } = "";

        [Column("kind")]
        public string Kind { get; set; } = "";

        [Column("start_time")]
        public string? StartTime { get; set; }

        [Column("unit_id")]
        public string? UnitId { get; set; }

        [Column("group_number")]
        public string? GroupNumber { get; set; }

        [Column("course_id")]
        public string? CourseId { get; set; }

        [Column("classtype_id")]
        public string? ClassTypeId { get; set; }

        [Column("title_pl")]
        public string TitlePl { get; set; } = "";

        [Column("title_en")]
        public string TitleEn { get; set; } = "";

        [Column("classtype_pl")]
        public string? ClassTypePl { get; set; }

        [Column("classtype_en")]
        public string? ClassTypeEn { get; set; }

        [Column("from_date")]
        public string? FromDate { get; set; }

        [Column("to_date")]
        public string? ToDate { get; set; }

        [Column("parity")]
        public string Parity { get; set; } = "";

        [Column("created_at")]
        public string CreatedAt { get; set; } = "";

        [Column("custom_activity_id")]
        public long? CustomActivityId { get; set; }
    }
}
