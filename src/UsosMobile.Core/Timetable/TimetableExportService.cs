using UsosMobile.Core.Abstractions;

namespace UsosMobile.Core.Timetable;

/// <summary>Postęp składania planu semestru: tygodnie gotowe z wszystkich.</summary>
/// <param name="Done">Tygodnie gotowe.</param>
/// <param name="Total">Wszystkie tygodnie.</param>
public sealed record ExportProgress(int Done, int Total);

/// <summary>Plan semestru do eksportu: widoczne zajęcia tak, jak pokazuje je plan w aplikacji.</summary>
/// <param name="Semester">Semestr.</param>
/// <param name="Weeks">Poniedziałki tygodni planu (całego semestru albo od tygodnia pierwszego dnia).</param>
/// <param name="Activities">Zajęcia bez ukrytych, z zajęciami własnymi i zmianami, w kolejności rozpoczęcia.</param>
/// <param name="MissingWeeks">Poniedziałki tygodni bez planu z USOS (brak w pamięci i błąd pobrania).</param>
public sealed record SemesterTimetable(
    Semester Semester,
    IReadOnlyList<DateOnly> Weeks,
    IReadOnlyList<ComposedActivity> Activities,
    IReadOnlyList<DateOnly> MissingWeeks)
{
    /// <summary>Czy są wszystkie tygodnie z USOS.</summary>
    public bool IsComplete => MissingWeeks.Count == 0;
}

/// <summary>
/// Składa plan całego semestru do eksportu: tydzień po tygodniu, najpierw z pamięci, brakujące i nieaktualne
/// tygodnie z USOS (kilka naraz), każdy złożony jak na ekranie planu (<see cref="TimetableComposer.ComposeWeek"/>).
/// </summary>
/// <remarks>
/// Parzystość tygodni: ustawienie semestru i sygnały z USOS ze wszystkich tygodni semestru
/// (<see cref="WeekParityResolver"/>). Przy błędzie USOS zostaje tydzień z pamięci; bez niego tydzień trafia
/// do <see cref="SemesterTimetable.MissingWeeks"/> (zajęcia własne w nim zostają).
/// </remarks>
public sealed class TimetableExportService
{
    /// <summary>Najwięcej tygodni pobieranych z USOS jednocześnie.</summary>
    public const int MaxParallelRefreshes = 4;

    private readonly ITimetableRepository _repository;
    private readonly CustomTimetableService _custom;
    private readonly HideRuleService _hideRules;
    private readonly SemesterParitySettings _parity;
    private readonly TimeProvider _time;

    /// <summary>Tworzy usługę.</summary>
    /// <param name="repository">Plan z pamięci i z USOS.</param>
    /// <param name="custom">Zajęcia własne i zmiany.</param>
    /// <param name="hideRules">Reguły ukrycia.</param>
    /// <param name="settings">Ustawienia (parzystość semestru).</param>
    /// <param name="time">Zegar (ważność tygodni w pamięci); domyślnie systemowy.</param>
    public TimetableExportService(
        ITimetableRepository repository,
        CustomTimetableService custom,
        HideRuleService hideRules,
        ISettingsStore settings,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(custom);
        ArgumentNullException.ThrowIfNull(hideRules);
        ArgumentNullException.ThrowIfNull(settings);

        _repository = repository;
        _custom = custom;
        _hideRules = hideRules;
        _parity = new SemesterParitySettings(settings);
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Poniedziałki tygodni semestru, od pierwszego do ostatniego (z sesją i przerwą).</summary>
    /// <param name="semester">Semestr.</param>
    public static IReadOnlyList<DateOnly> WeeksOf(Semester semester)
    {
        ArgumentNullException.ThrowIfNull(semester);

        var weeks = new List<DateOnly>();
        for (var monday = semester.FirstWeekMonday; monday <= semester.LastDay; monday = monday.AddDays(7))
        {
            weeks.Add(monday);
        }

        return weeks;
    }

    /// <summary>Składa plan semestru (całego albo od podanego dnia).</summary>
    /// <param name="semester">Semestr.</param>
    /// <param name="cacheOnly">Tylko tygodnie z pamięci, bez USOS (sprawdzenie zmian po eksporcie).</param>
    /// <param name="from">
    /// Pierwszy dzień planu: pobierane są tygodnie od tygodnia tego dnia, a zajęcia wcześniejsze pominięte;
    /// <see langword="null"/> – cały semestr.
    /// </param>
    /// <param name="progress">Postęp; wywoływany z dowolnego wątku.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    public async Task<SemesterTimetable> ComposeSemesterAsync(
        Semester semester,
        bool cacheOnly,
        DateOnly? from = null,
        IProgress<ExportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var firstWeek = from is { } day ? WeekStart.Of(day) : DateOnly.MinValue;
        var firstStart = (from ?? DateOnly.MinValue).ToDateTime(TimeOnly.MinValue);
        var weeks = WeeksOf(semester).Where(monday => monday >= firstWeek).ToList();
        var loaded = new CachedWeek?[weeks.Count];
        var done = 0;
        progress?.Report(new ExportProgress(0, weeks.Count));

        using (var gate = new SemaphoreSlim(MaxParallelRefreshes))
        {
            await Task.WhenAll(weeks.Select(async (monday, index) =>
            {
                loaded[index] = await LoadWeekAsync(monday, cacheOnly, gate, cancellationToken).ConfigureAwait(false);
                progress?.Report(new ExportProgress(Interlocked.Increment(ref done), weeks.Count));
            })).ConfigureAwait(false);
        }

        var custom = await _custom.GetAsync(cancellationToken).ConfigureAwait(false);
        var rules = await _hideRules.GetAsync(cancellationToken).ConfigureAwait(false);
        var signals = UsosParitySignals.From(loaded.OfType<CachedWeek>().SelectMany(week => week.Activities));
        WeekParity ParityOf(DateOnly day) =>
            WeekParityResolver.Resolve(day, _parity.Get(SemesterCalendar.For(day)), signals).Parity;

        var activities = new List<ComposedActivity>();
        var missing = new List<DateOnly>();
        for (var i = 0; i < weeks.Count; i++)
        {
            if (loaded[i] is null)
            {
                missing.Add(weeks[i]);
            }

            var week = TimetableComposer.ComposeWeek(
                weeks[i],
                loaded[i]?.Activities ?? [],
                custom.Activities,
                custom.Overrides,
                rules,
                ParityOf);
            activities.AddRange(week.Where(activity => !activity.IsHidden && activity.Activity.Start >= firstStart));
        }

        return new SemesterTimetable(semester, weeks, activities, missing);
    }

    private async Task<CachedWeek?> LoadWeekAsync(DateOnly monday, bool cacheOnly, SemaphoreSlim gate, CancellationToken ct)
    {
        var cached = await _repository.GetCachedWeekAsync(monday, ct).ConfigureAwait(false);
        if (cacheOnly || (cached is not null && !cached.IsStale(_time.GetUtcNow())))
        {
            return cached;
        }

        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await _repository.RefreshWeekAsync(monday, ct).ConfigureAwait(false);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Bez sieci albo błąd USOS: zostaje tydzień z pamięci (o ile jest).
            return cached;
        }
        finally
        {
            gate.Release();
        }
    }
}
