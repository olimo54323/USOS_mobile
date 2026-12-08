using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsosMobile.Core.Abstractions;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Timetable;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Settings;

namespace UsosMobile.Presentation.Timetable;

/// <summary>
/// Ekran „Plan”: tydzień lub dzień z USOS w trybie „najpierw cache”, nagłówek z numerem i parzystością
/// tygodnia, ustawienie parzystości semestru.
/// </summary>
/// <remarks>
/// <para>Ładowanie: najpierw plan z bazy (od razu, bez sieci), potem odświeżenie z USOS, gdy planu nie ma albo
/// jest starszy niż <see cref="CachedWeek.RefreshAfter"/>; „Odśwież” pobiera zawsze. Nieudane odświeżenie zostawia
/// plan z bazy i włącza komunikat <see cref="IsOffline"/>. Na koniec po cichu pobierany jest następny tydzień.
/// Przejście do innego tygodnia przerywa poprzednie ładowanie.</para>
/// <para>Parzystość z USOS liczona jest z zajęć co dwa tygodnie ze wszystkich wczytanych tygodni semestru, więc
/// tydzień bez takich zajęć jej nie zmienia. Singleton – subskrybuje zmianę języka i logowania.</para>
/// </remarks>
public sealed class TimetableViewModel : ObservableObject
{
    private readonly ITimetableRepository _repository;
    private readonly AuthService _auth;
    private readonly ILocalizationService _localization;
    private readonly SemesterParitySettings _paritySettings;
    private readonly TimeProvider _time;
    private readonly HashSet<UsosParitySignal> _signals = [];

    private CancellationTokenSource? _loadCancellation;
    private CachedWeek? _week;
    private DateTimeOffset? _offlineSince;
    private SemesterWeek _semesterWeek;

    private DateOnly _weekMonday;
    private DateOnly _selectedDay;
    private TimetableViewMode _mode = TimetableViewMode.Week;
    private IReadOnlyList<TimetableItemViewModel> _items = [];
    private WeekLayoutResult _layout;
    private bool _isLoading;
    private bool _hasError;

    /// <summary>Tworzy ekran ustawiony na bieżący tydzień.</summary>
    /// <param name="repository">Plan „najpierw cache”.</param>
    /// <param name="auth">Sesja (wylogowanie czyści ekran).</param>
    /// <param name="localization">Teksty i bieżący język.</param>
    /// <param name="settings">Magazyn ustawień (parzystość semestru).</param>
    /// <param name="time">Zegar; domyślnie systemowy.</param>
    public TimetableViewModel(
        ITimetableRepository repository,
        AuthService auth,
        ILocalizationService localization,
        ISettingsStore settings,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(auth);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(settings);

        _repository = repository;
        _auth = auth;
        _localization = localization;
        _paritySettings = new SemesterParitySettings(settings);
        _time = time ?? TimeProvider.System;

        _selectedDay = Today;
        _weekMonday = WeekStart.Of(_selectedDay);
        _semesterWeek = ResolveWeek();
        _layout = Arrange();

        ParityOptions =
        [
            ParityOption("Timetable_ParitySetting_Auto", ParitySetting.Auto),
            ParityOption("Timetable_ParitySetting_StartsOdd", ParitySetting.StartsOdd),
            ParityOption("Timetable_ParitySetting_StartsEven", ParitySetting.StartsEven),
        ];
        SyncParityOptions();

        // Równoległe wykonania dozwolone: kolejne przejście ma przerwać trwające ładowanie, a nie czekać.
        LoadCommand = new AsyncRelayCommand(() => LoadWeekAsync(_weekMonday, force: false), AsyncRelayCommandOptions.AllowConcurrentExecutions);
        RefreshCommand = new AsyncRelayCommand(() => LoadWeekAsync(_weekMonday, force: true), AsyncRelayCommandOptions.AllowConcurrentExecutions);
        NextCommand = new AsyncRelayCommand(() => MoveToAsync(_selectedDay.AddDays(Step)), AsyncRelayCommandOptions.AllowConcurrentExecutions);
        PreviousCommand = new AsyncRelayCommand(() => MoveToAsync(_selectedDay.AddDays(-Step)), AsyncRelayCommandOptions.AllowConcurrentExecutions);
        TodayCommand = new AsyncRelayCommand(() => MoveToAsync(Today), AsyncRelayCommandOptions.AllowConcurrentExecutions);
        ShowWeekCommand = new RelayCommand(() => SetMode(TimetableViewMode.Week));
        ShowDayCommand = new RelayCommand(() => SetMode(TimetableViewMode.Day));
        SelectDayCommand = new RelayCommand<DateOnly>(SelectDay);

        _localization.PropertyChanged += OnLanguageChanged;
        _auth.StateChanged += OnAuthStateChanged;
    }

    /// <summary>Poniedziałek pokazywanego tygodnia.</summary>
    public DateOnly WeekMonday
    {
        get => _weekMonday;
        private set => SetProperty(ref _weekMonday, value);
    }

    /// <summary>Dzień pokazywany w trybie dnia (w trybie tygodnia – dzień, od którego liczą się przejścia).</summary>
    public DateOnly SelectedDay
    {
        get => _selectedDay;
        private set => SetProperty(ref _selectedDay, value);
    }

    /// <summary>Tydzień albo dzień.</summary>
    public TimetableViewMode Mode
    {
        get => _mode;
        private set
        {
            if (SetProperty(ref _mode, value))
            {
                OnPropertyChanged(nameof(IsWeekMode));
                OnPropertyChanged(nameof(IsDayMode));
            }
        }
    }

    /// <summary>Czy pokazany jest tydzień.</summary>
    public bool IsWeekMode => _mode == TimetableViewMode.Week;

    /// <summary>Czy pokazany jest jeden dzień.</summary>
    public bool IsDayMode => _mode == TimetableViewMode.Day;

    /// <summary>Zajęcia wczytanego tygodnia w kolejności rozpoczęcia.</summary>
    public IReadOnlyList<TimetableItemViewModel> Items
    {
        get => _items;
        private set => SetProperty(ref _items, value);
    }

    /// <summary>Siatka do narysowania: dni, godziny i bloki.</summary>
    public WeekLayoutResult Layout
    {
        get => _layout;
        private set => SetProperty(ref _layout, value);
    }

    /// <summary>Numer tygodnia w semestrze.</summary>
    public int WeekNumber => _semesterWeek.Number;

    /// <summary>Parzystość tygodnia.</summary>
    public WeekParity Parity => _semesterWeek.Parity;

    /// <summary>Skąd wzięła się parzystość.</summary>
    public ParitySource ParitySource => _semesterWeek.Source;

    /// <summary>Nagłówek, np. „Tydzień 3 · nieparzysty · 12–18 paź”.</summary>
    public string Header => string.Format(
        Culture,
        _localization["Timetable_WeekHeader"],
        WeekNumber,
        _localization[Parity == WeekParity.Odd ? "Timetable_Odd" : "Timetable_Even"],
        DateRangeText);

    /// <summary>Zakres dat tygodnia, np. „12–18 paź” albo „28 wrz – 4 paź”.</summary>
    public string DateRangeText
    {
        get
        {
            var sunday = _weekMonday.AddDays(6);
            return _weekMonday.Month == sunday.Month
                ? $"{_weekMonday.Day}–{sunday.ToString("d MMM", Culture)}"
                : $"{_weekMonday.ToString("d MMM", Culture)} – {sunday.ToString("d MMM", Culture)}";
        }
    }

    /// <summary>Dzień w trybie dnia, np. „środa, 7 października”.</summary>
    public string SelectedDayText => _selectedDay.ToString("dddd, d MMMM", Culture);

    /// <summary>Skąd parzystość, w bieżącym języku.</summary>
    public string ParitySourceText => _localization[ParitySource switch
    {
        ParitySource.Usos => "Timetable_ParitySource_Usos",
        ParitySource.Manual => "Timetable_ParitySource_Manual",
        _ => "Timetable_ParitySource_Default",
    }];

    /// <summary>
    /// Czy ustawienie parzystości działa: nie, gdy rozstrzyga USOS (wtedy widok pokazuje
    /// <see cref="ParityLockedText"/>).
    /// </summary>
    public bool CanChangeParity => ParitySource != ParitySource.Usos;

    /// <summary>Objaśnienie, dlaczego ustawienie parzystości nie działa.</summary>
    public string ParityLockedText => _localization["Timetable_ParitySetting_LockedByUsos"];

    /// <summary>Ustawienie parzystości semestru pokazywanego tygodnia: automatycznie, nieparzysty, parzysty.</summary>
    public IReadOnlyList<SelectableOption> ParityOptions { get; }

    /// <summary>Czy trwa ładowanie pokazywanego tygodnia.</summary>
    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    /// <summary>Czy odświeżenie się nie udało, a pokazany jest plan z bazy.</summary>
    public bool IsOffline => _offlineSince.HasValue;

    /// <summary>Komunikat offline z czasem pobrania pokazanego planu.</summary>
    public string OfflineMessage => _offlineSince is { } since
        ? string.Format(
            Culture,
            _localization["Timetable_Offline"],
            TimeZoneInfo.ConvertTime(since, _time.LocalTimeZone).ToString("d MMM HH:mm", Culture))
        : "";

    /// <summary>Czy nie ma ani planu z bazy, ani z USOS.</summary>
    public bool HasError
    {
        get => _hasError;
        private set => SetProperty(ref _hasError, value);
    }

    /// <summary>Komunikat błędu.</summary>
    public string ErrorMessage => _localization["Timetable_LoadError"];

    /// <summary>Czy plan jest wczytany, a w pokazanym tygodniu lub dniu nie ma zajęć.</summary>
    public bool IsEmpty => _week is not null && _layout.Blocks.Count == 0;

    /// <summary>Komunikat pustego tygodnia lub dnia.</summary>
    public string EmptyMessage => _localization[IsDayMode ? "Timetable_EmptyDay" : "Timetable_EmptyWeek"];

    /// <summary>Wczytuje pokazywany tydzień (przy wejściu na ekran).</summary>
    public IAsyncRelayCommand LoadCommand { get; }

    /// <summary>Pobiera pokazywany tydzień z USOS bez względu na wiek planu w bazie.</summary>
    public IAsyncRelayCommand RefreshCommand { get; }

    /// <summary>Następny tydzień (w trybie dnia – następny dzień).</summary>
    public IAsyncRelayCommand NextCommand { get; }

    /// <summary>Poprzedni tydzień (w trybie dnia – poprzedni dzień).</summary>
    public IAsyncRelayCommand PreviousCommand { get; }

    /// <summary>Dzisiejszy tydzień i dzień.</summary>
    public IAsyncRelayCommand TodayCommand { get; }

    /// <summary>Widok tygodnia.</summary>
    public IRelayCommand ShowWeekCommand { get; }

    /// <summary>Widok dnia (dziś, jeśli leży w pokazywanym tygodniu; inaczej poniedziałek).</summary>
    public IRelayCommand ShowDayCommand { get; }

    /// <summary>Widok wybranego dnia pokazywanego tygodnia.</summary>
    public IRelayCommand<DateOnly> SelectDayCommand { get; }

    private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    private int Step => IsDayMode ? 1 : 7;

    private CultureInfo Culture => CultureInfo.GetCultureInfo(_localization.CurrentLanguageCode == "en" ? "en-GB" : "pl-PL");

    private async Task MoveToAsync(DateOnly day)
    {
        SelectedDay = day;
        var monday = WeekStart.Of(day);
        if (monday != _weekMonday || _week is null)
        {
            await LoadWeekAsync(monday, force: false);
        }
        else
        {
            RefreshView();
        }
    }

    private async Task LoadWeekAsync(DateOnly monday, bool force)
    {
        _loadCancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        _loadCancellation = cancellation;
        var ct = cancellation.Token;

        if (monday != _weekMonday)
        {
            // Nowy tydzień: stary plan znika od razu, żeby nie wyglądał na plan nowego tygodnia.
            WeekMonday = monday;
            Show(null);
        }

        HasError = false;
        IsLoading = true;

        CachedWeek? cached = null;
        try
        {
            cached = await _repository.GetCachedWeekAsync(monday, ct);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            if (cached is not null)
            {
                Show(cached);
            }

            if (cached is null || force || cached.IsStale(_time.GetUtcNow()))
            {
                var fresh = await _repository.RefreshWeekAsync(monday, ct);
                if (ct.IsCancellationRequested)
                {
                    return;
                }

                Show(fresh);
            }

            SetOffline(null);
        }
        catch (Exception)
        {
            // Przerwane przejściem albo wylogowaniem (401 kończy sesję i czyści ekran) – nic do pokazania.
            if (ct.IsCancellationRequested || !_auth.IsSignedIn)
            {
                return;
            }

            if (cached is not null)
            {
                SetOffline(cached.FetchedAt);
            }
            else
            {
                HasError = true;
            }

            return;
        }
        finally
        {
            if (ReferenceEquals(_loadCancellation, cancellation))
            {
                IsLoading = false;
            }
        }

        await PrefetchAsync(monday.AddDays(7), ct);
    }

    // Następny tydzień trafia do bazy w tle; błąd jest bez znaczenia (pobierze się przy przejściu).
    private async Task PrefetchAsync(DateOnly monday, CancellationToken ct)
    {
        try
        {
            var week = await _repository.GetCachedWeekAsync(monday, ct);
            if (week is null || week.IsStale(_time.GetUtcNow()))
            {
                week = await _repository.RefreshWeekAsync(monday, ct);
            }

            if (!ct.IsCancellationRequested)
            {
                AddSignals(week.Activities);
                RefreshHeader();
            }
        }
        catch (Exception)
        {
            // Ciche: wczytywanie z wyprzedzeniem nie pokazuje błędów.
        }
    }

    private void Show(CachedWeek? week)
    {
        _week = week;
        if (week is not null)
        {
            AddSignals(week.Activities);
        }

        Items = CreateItems();
        RefreshView();
    }

    private IReadOnlyList<TimetableItemViewModel> CreateItems() =>
        _week is null
            ? []
            : [.. _week.Activities.OrderBy(a => a.Start).ThenBy(a => a.End).Select(a => new TimetableItemViewModel(a, _localization))];

    private void AddSignals(IEnumerable<TimetableActivity> activities)
    {
        foreach (var signal in UsosParitySignals.From(activities))
        {
            _signals.Add(signal);
        }
    }

    private void SetMode(TimetableViewMode mode)
    {
        if (mode == TimetableViewMode.Day && WeekStart.Of(_selectedDay) != _weekMonday)
        {
            SelectedDay = WeekStart.Of(Today) == _weekMonday ? Today : _weekMonday;
        }

        Mode = mode;
        RefreshView();
    }

    private void SelectDay(DateOnly day)
    {
        SelectedDay = day;
        Mode = TimetableViewMode.Day;
        RefreshView();
    }

    private void SetParity(ParitySetting setting)
    {
        if (CanChangeParity)
        {
            _paritySettings.Set(_semesterWeek.Semester, setting);
        }

        RefreshHeader();
    }

    private SelectableOption ParityOption(string titleKey, ParitySetting setting) =>
        new(titleKey, _localization[titleKey], () => SetParity(setting));

    private void SyncParityOptions()
    {
        var selected = (int)_paritySettings.Get(_semesterWeek.Semester);
        for (var i = 0; i < ParityOptions.Count; i++)
        {
            ParityOptions[i].SetSelectedSilently(i == selected);
        }
    }

    private SemesterWeek ResolveWeek()
    {
        // W trybie dnia liczy się wybrany dzień (tydzień na granicy semestrów może należeć do dwóch).
        var day = IsDayMode ? _selectedDay : _weekMonday;
        return WeekParityResolver.Resolve(day, _paritySettings.Get(SemesterCalendar.For(day)), _signals);
    }

    private WeekLayoutResult Arrange() => WeekLayout.Arrange(_weekMonday, _items, _mode, _selectedDay);

    private void RefreshView()
    {
        Layout = Arrange();
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyMessage));
        OnPropertyChanged(nameof(SelectedDayText));
        RefreshHeader();
    }

    private void RefreshHeader()
    {
        _semesterWeek = ResolveWeek();
        OnPropertyChanged(nameof(WeekNumber));
        OnPropertyChanged(nameof(Parity));
        OnPropertyChanged(nameof(ParitySource));
        OnPropertyChanged(nameof(ParitySourceText));
        OnPropertyChanged(nameof(CanChangeParity));
        OnPropertyChanged(nameof(DateRangeText));
        OnPropertyChanged(nameof(Header));
        SyncParityOptions();
    }

    private void SetOffline(DateTimeOffset? since)
    {
        _offlineSince = since;
        OnPropertyChanged(nameof(IsOffline));
        OnPropertyChanged(nameof(OfflineMessage));
    }

    private void OnAuthStateChanged(object? sender, AuthStateChangedEventArgs e)
    {
        if (e.Reason is AuthStateChangeReason.SignedOut or AuthStateChangeReason.Expired)
        {
            // Plan należy do sesji: po wylogowaniu nic z niego nie zostaje na ekranie ani w pamięci.
            _loadCancellation?.Cancel();
            _signals.Clear();
            HasError = false;
            IsLoading = false;
            SetOffline(null);
            Show(null);
        }
    }

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        foreach (var option in ParityOptions)
        {
            option.Title = _localization[option.TitleKey];
        }

        Items = CreateItems();
        RefreshView();
        OnPropertyChanged(nameof(OfflineMessage));
        OnPropertyChanged(nameof(ErrorMessage));
        OnPropertyChanged(nameof(ParityLockedText));
    }
}
