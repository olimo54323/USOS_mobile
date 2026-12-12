using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsosMobile.Core.Abstractions;
using UsosMobile.Core.Calendar;
using UsosMobile.Core.Settings;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Presentation.Auth;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Sharing;

namespace UsosMobile.Presentation.Timetable;

/// <summary>
/// Ekran „Kalendarz Google”: subskrypcja planu z USOS (link <c>webcal</c> do wklejenia w Kalendarzu Google)
/// i eksport bieżącego semestru do pliku <c>.ics</c> do importu.
/// </summary>
/// <remarks>
/// Link subskrypcji zawiera sekretny klucz, dlatego trafia tylko do schowka: nie jest pokazywany, zapisywany ani
/// logowany. Kalendarz z subskrypcji to plan taki jak w USOS – bez reguł ukrycia, zajęć własnych i zmian
/// z „Modyfikuj”; plik <c>.ics</c> jest złożony tak jak plan w aplikacji. Po eksporcie zapamiętujemy skrót treści
/// pliku dla semestru, a przy wejściu na ekran porównujemy go z planem z pamięci – gdy się różni, przypominamy
/// o ponownym eksporcie.
/// </remarks>
public sealed class CalendarExportViewModel : ObservableObject
{
    /// <summary>Strona Kalendarza Google „Dodaj kalendarz z adresu URL”.</summary>
    public static readonly Uri GoogleCalendarAddByUrl = new("https://calendar.google.com/calendar/u/0/r/settings/addbyurl");

    /// <summary>Typ MIME pliku kalendarza.</summary>
    public const string IcsContentType = "text/calendar";

    private readonly IUsosDataSource _usos;
    private readonly IClipboardService _clipboard;
    private readonly IExternalBrowser _browser;
    private readonly ILocalizationService _localization;
    private readonly TimetableExportService _export;
    private readonly IFileSharer _files;
    private readonly ISettingsStore _settings;
    private readonly TimeProvider _time;
    private bool _isCopied;
    private bool _hasError;
    private bool _isExporting;
    private double _exportProgress;
    private bool _isExported;
    private bool _hasExportError;
    private int _missingWeeks;
    private bool _isPlanChanged;

    /// <summary>Tworzy ekran.</summary>
    /// <param name="usos">Dane z USOS (link subskrypcji).</param>
    /// <param name="clipboard">Schowek.</param>
    /// <param name="browser">Przeglądarka (Kalendarz Google w sieci).</param>
    /// <param name="localization">Teksty i bieżący język (język kalendarza).</param>
    /// <param name="export">Plan semestru do eksportu.</param>
    /// <param name="files">Udostępnianie pliku.</param>
    /// <param name="settings">Ustawienia (skrót ostatniego eksportu).</param>
    /// <param name="time">Zegar (bieżący semestr, chwila eksportu); domyślnie systemowy.</param>
    public CalendarExportViewModel(
        IUsosDataSource usos,
        IClipboardService clipboard,
        IExternalBrowser browser,
        ILocalizationService localization,
        TimetableExportService export,
        IFileSharer files,
        ISettingsStore settings,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(usos);
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(browser);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(export);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(settings);

        _usos = usos;
        _clipboard = clipboard;
        _browser = browser;
        _localization = localization;
        _export = export;
        _files = files;
        _settings = settings;
        _time = time ?? TimeProvider.System;

        LoadCommand = new AsyncRelayCommand(LoadAsync);
        CopyLinkCommand = new AsyncRelayCommand(CopyLinkAsync);
        OpenGoogleCalendarCommand = new AsyncRelayCommand(() => _browser.OpenAsync(GoogleCalendarAddByUrl, CancellationToken.None));
        ExportCommand = new AsyncRelayCommand(ExportAsync);
    }

    /// <summary>Czy link jest w schowku (komunikat „Skopiowano”).</summary>
    public bool IsCopied
    {
        get => _isCopied;
        private set => SetProperty(ref _isCopied, value);
    }

    /// <summary>Czy pobranie linku się nie udało.</summary>
    public bool HasError
    {
        get => _hasError;
        private set => SetProperty(ref _hasError, value);
    }

    /// <summary>Czy trwa przygotowanie pliku.</summary>
    public bool IsExporting
    {
        get => _isExporting;
        private set => SetProperty(ref _isExporting, value);
    }

    /// <summary>Postęp przygotowania pliku, od 0 do 1.</summary>
    public double ExportFraction
    {
        get => _exportProgress;
        private set => SetProperty(ref _exportProgress, value);
    }

    /// <summary>Czy plik został przygotowany i przekazany do udostępnienia.</summary>
    public bool IsExported
    {
        get => _isExported;
        private set => SetProperty(ref _isExported, value);
    }

    /// <summary>Czy przygotowanie pliku się nie udało.</summary>
    public bool HasExportError
    {
        get => _hasExportError;
        private set => SetProperty(ref _hasExportError, value);
    }

    /// <summary>Czy w ostatnim pliku zabrakło tygodni z USOS.</summary>
    public bool HasMissingWeeks => _missingWeeks > 0;

    /// <summary>Ostrzeżenie o tygodniach bez planu z USOS.</summary>
    public string MissingWeeksText =>
        string.Format(CultureInfo.CurrentCulture, _localization["Timetable_CalendarExportMissing"], _missingWeeks);

    /// <summary>Czy plan zmienił się od ostatniego eksportu (przypomnienie o ponownym eksporcie).</summary>
    public bool IsPlanChanged
    {
        get => _isPlanChanged;
        private set => SetProperty(ref _isPlanChanged, value);
    }

    /// <summary>Wejście na ekran: czyści komunikaty i sprawdza, czy plan zmienił się od ostatniego eksportu.</summary>
    public IAsyncRelayCommand LoadCommand { get; }

    /// <summary>Pobiera link subskrypcji z USOS i kopiuje go do schowka.</summary>
    public IAsyncRelayCommand CopyLinkCommand { get; }

    /// <summary>Otwiera w przeglądarce Kalendarz Google na stronie „Z adresu URL”.</summary>
    public IAsyncRelayCommand OpenGoogleCalendarCommand { get; }

    /// <summary>Składa plan bieżącego semestru, zapisuje go do pliku <c>.ics</c> i otwiera „Udostępnij”.</summary>
    public IAsyncRelayCommand ExportCommand { get; }

    /// <summary>Czyści komunikaty.</summary>
    public void Reset()
    {
        IsCopied = false;
        HasError = false;
        IsExported = false;
        HasExportError = false;
        SetMissingWeeks(0);
    }

    private Semester CurrentSemester => SemesterCalendar.For(DateOnly.FromDateTime(_time.GetLocalNow().DateTime));

    private string CalendarName => _localization["Timetable_CalendarIcsName"];

    private static string FingerprintKey(Semester semester) => SettingsKeys.TimetableExportPrefix + semester.Id;

    private async Task LoadAsync()
    {
        Reset();
        IsPlanChanged = false;

        var semester = CurrentSemester;
        if (_settings.GetString(FingerprintKey(semester)) is not { Length: > 0 } exported)
        {
            return;
        }

        try
        {
            // Tylko pamięć, bez USOS: przy brakujących tygodniach nie wiadomo, czy plan się zmienił.
            var plan = await _export.ComposeSemesterAsync(semester, cacheOnly: true);
            if (plan.IsComplete)
            {
                var events = CalendarExportEvents.From(plan.Activities, _localization);
                IsPlanChanged = IcsWriter.Fingerprint(events, CalendarName) != exported;
            }
        }
        catch (Exception)
        {
            // Przypomnienie to tylko podpowiedź – błąd odczytu go nie pokazuje.
        }
    }

    private async Task CopyLinkAsync()
    {
        IsCopied = false;
        HasError = false;
        try
        {
            var url = await _usos.GetTimetableShareUrlAsync(_localization.CurrentLanguageCode);
            await _clipboard.SetTextAsync(url.ToString());
            IsCopied = true;
        }
        catch (Exception)
        {
            // Bez szczegółów (ani adresu): link to sekret, a przyczyna to zwykle brak sieci albo sesji.
            HasError = true;
        }
    }

    private async Task ExportAsync()
    {
        IsExported = false;
        HasExportError = false;
        SetMissingWeeks(0);
        ExportFraction = 0;
        IsExporting = true;
        try
        {
            var semester = CurrentSemester;
            var progress = new Progress<ExportProgress>(p => ExportFraction = p.Total == 0 ? 1 : (double)p.Done / p.Total);
            var plan = await _export.ComposeSemesterAsync(semester, cacheOnly: false, progress);

            // Bez żadnego tygodnia z USOS plik byłby pusty albo prawie pusty – lepiej powiedzieć o błędzie.
            if (plan.MissingWeeks.Count == plan.Weeks.Count)
            {
                HasExportError = true;
                return;
            }

            var events = CalendarExportEvents.From(plan.Activities, _localization);
            var content = IcsWriter.Write(events, CalendarName, _time.GetUtcNow());
            await _files.ShareAsync($"plan-{semester.Id}.ics", content, IcsContentType, _localization["Timetable_CalendarExportShareTitle"]);

            // Skrót także przy brakujących tygodniach: gdy później dojdą do pamięci, przypomnienie pokaże zmianę.
            _settings.SetString(FingerprintKey(semester), IcsWriter.Fingerprint(events, CalendarName));
            SetMissingWeeks(plan.MissingWeeks.Count);
            IsPlanChanged = false;
            IsExported = true;
        }
        catch (Exception)
        {
            HasExportError = true;
        }
        finally
        {
            IsExporting = false;
        }
    }

    private void SetMissingWeeks(int count)
    {
        if (_missingWeeks == count)
        {
            return;
        }

        _missingWeeks = count;
        OnPropertyChanged(nameof(HasMissingWeeks));
        OnPropertyChanged(nameof(MissingWeeksText));
    }
}
