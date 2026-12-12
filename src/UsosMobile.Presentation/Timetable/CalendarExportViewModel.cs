using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsosMobile.Core.Usos;
using UsosMobile.Presentation.Auth;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Sharing;

namespace UsosMobile.Presentation.Timetable;

/// <summary>
/// Ekran „Kalendarz Google”: subskrypcja planu z USOS (link <c>webcal</c> do wklejenia w Kalendarzu Google).
/// </summary>
/// <remarks>
/// Link zawiera sekretny klucz, dlatego trafia tylko do schowka: nie jest pokazywany, zapisywany ani logowany.
/// Kalendarz z subskrypcji to plan taki jak w USOS – bez reguł ukrycia, zajęć własnych i zmian z „Modyfikuj”.
/// </remarks>
public sealed class CalendarExportViewModel : ObservableObject
{
    /// <summary>Strona Kalendarza Google „Dodaj kalendarz z adresu URL”.</summary>
    public static readonly Uri GoogleCalendarAddByUrl = new("https://calendar.google.com/calendar/u/0/r/settings/addbyurl");

    private readonly IUsosDataSource _usos;
    private readonly IClipboardService _clipboard;
    private readonly IExternalBrowser _browser;
    private readonly ILocalizationService _localization;
    private bool _isCopied;
    private bool _hasError;

    /// <summary>Tworzy ekran.</summary>
    /// <param name="usos">Dane z USOS (link subskrypcji).</param>
    /// <param name="clipboard">Schowek.</param>
    /// <param name="browser">Przeglądarka (Kalendarz Google w sieci).</param>
    /// <param name="localization">Bieżący język (język kalendarza).</param>
    public CalendarExportViewModel(
        IUsosDataSource usos,
        IClipboardService clipboard,
        IExternalBrowser browser,
        ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(usos);
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(browser);
        ArgumentNullException.ThrowIfNull(localization);

        _usos = usos;
        _clipboard = clipboard;
        _browser = browser;
        _localization = localization;

        CopyLinkCommand = new AsyncRelayCommand(CopyLinkAsync);
        OpenGoogleCalendarCommand = new AsyncRelayCommand(() => _browser.OpenAsync(GoogleCalendarAddByUrl, CancellationToken.None));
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

    /// <summary>Pobiera link subskrypcji z USOS i kopiuje go do schowka.</summary>
    public IAsyncRelayCommand CopyLinkCommand { get; }

    /// <summary>Otwiera w przeglądarce Kalendarz Google na stronie „Z adresu URL”.</summary>
    public IAsyncRelayCommand OpenGoogleCalendarCommand { get; }

    /// <summary>Czyści komunikaty (przy wejściu na ekran).</summary>
    public void Reset()
    {
        IsCopied = false;
        HasError = false;
    }

    private async Task CopyLinkAsync()
    {
        Reset();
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
}
