using UsosMobile.Core.Auth;
using UsosMobile.Core.Settings;
using UsosMobile.Core.Timetable;
using UsosMobile.Presentation.Sharing;
using UsosMobile.Presentation.Tests.Auth;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Tests.More;
using UsosMobile.Presentation.Timetable;
using static UsosMobile.Presentation.Tests.Timetable.TimetableTestData;

namespace UsosMobile.Presentation.Tests.Timetable;

public class CalendarExportViewModelTests
{
    // „Dziś” = środa 7.10.2026, semestr zimowy 2026/2027 (2026-Z).
    private static readonly DateTimeOffset Now = new(2026, 10, 7, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly ThisWeek = new(2026, 10, 5);
    private const string ExportKey = SettingsKeys.TimetableExportPrefix + "2026-Z";

    private readonly FakeUsosDataSource _usos = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly FakeExternalBrowser _browser = new();
    private readonly FakeLocalizationService _localization = new();
    private readonly FakeTimetableRepository _repository = new() { Now = Now };
    private readonly FakeFileSharer _files = new();
    private readonly InMemorySettingsStore _settings = new();
    private readonly InMemoryTokenStore _tokens = new();
    private readonly ManualTimeProvider _time = new(Now);
    private readonly AuthService _auth;
    private readonly TimetableExportService _export;

    public CalendarExportViewModelTests()
    {
        _auth = new AuthService(_tokens, new FakeAuthorizationFlow());
        var userKey = new CurrentUserKey(_auth, _usos, new InMemorySettingsStore());
        var hideRules = new HideRuleService(new FakeHideRuleRepository(), userKey, _auth);
        var custom = new CustomTimetableService(new FakeCustomTimetableRepository(), userKey, hideRules, _auth);
        _export = new TimetableExportService(_repository, custom, hideRules, _settings, _time);
    }

    private CalendarExportViewModel New() => new(_usos, _clipboard, _browser, _localization, _export, _files, _settings, _time);

    private async Task SignInAsync()
    {
        await _tokens.SaveAsync(new UsosSession("polsl", new AccessToken("T", "S")));
        await _auth.InitializeAsync();
    }

    private static TimetableActivity Lecture(DateOnly monday, int hour = 10) =>
        Activity(monday.AddDays(2).ToDateTime(new TimeOnly(hour, 0)), monday.AddDays(2).ToDateTime(new TimeOnly(hour + 1, 30)));

    [Fact]
    public async Task KopiujLink_LinkWSchowku_WJezykuAplikacji()
    {
        _localization.SetLanguage(AppLanguage.English);
        var vm = New();

        await vm.CopyLinkCommand.ExecuteAsync(null);

        Assert.Equal(new[] { _usos.ShareUrl.ToString() }, _clipboard.Texts);
        Assert.Equal(new[] { "en" }, _usos.ShareLanguages);
        Assert.True(vm.IsCopied);
        Assert.False(vm.HasError);
    }

    [Fact]
    public async Task KopiujLink_BladUsos_KomunikatIPustySchowek()
    {
        _usos.ShareError = new HttpRequestException("offline");
        var vm = New();

        await vm.CopyLinkCommand.ExecuteAsync(null);

        Assert.True(vm.HasError);
        Assert.False(vm.IsCopied);
        Assert.Empty(_clipboard.Texts);

        // Ponowna próba po powrocie sieci czyści błąd.
        _usos.ShareError = null;
        await vm.CopyLinkCommand.ExecuteAsync(null);

        Assert.False(vm.HasError);
        Assert.True(vm.IsCopied);
    }

    [Fact]
    public async Task KopiujLink_BladSchowka_Komunikat()
    {
        _clipboard.Error = new InvalidOperationException("schowek");
        var vm = New();

        await vm.CopyLinkCommand.ExecuteAsync(null);

        Assert.True(vm.HasError);
        Assert.False(vm.IsCopied);
    }

    [Fact]
    public async Task Reset_CzysciKomunikaty()
    {
        var vm = New();
        await vm.CopyLinkCommand.ExecuteAsync(null);

        vm.Reset();

        Assert.False(vm.IsCopied);
        Assert.False(vm.HasError);
    }

    [Fact]
    public async Task OtworzKalendarzGoogle_StronaZAdresuUrl()
    {
        var vm = New();

        await vm.OpenGoogleCalendarCommand.ExecuteAsync(null);

        Assert.Equal(new[] { CalendarExportViewModel.GoogleCalendarAddByUrl }, _browser.Opened);
        Assert.Empty(_usos.ShareLanguages);
    }

    [Fact]
    public async Task Eksport_PlikIcsSemestruIUdostepnienie()
    {
        await SignInAsync();
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = New();

        await vm.ExportCommand.ExecuteAsync(null);

        var shared = Assert.Single(_files.Shared);
        Assert.Equal("plan-2026-Z.ics", shared.FileName);
        Assert.Equal("text/calendar", shared.ContentType);
        Assert.Equal("pl:Timetable_CalendarExportShareTitle", shared.Title);
        Assert.StartsWith("BEGIN:VCALENDAR\r\n", shared.Content);
        Assert.Contains("DTSTART;TZID=Europe/Warsaw:20261007T100000", shared.Content);
        Assert.Contains("SUMMARY:Platforma .NET (WYK)", shared.Content);
        Assert.Single(shared.Content.Split("\r\n"), line => line == "BEGIN:VEVENT");
        Assert.True(vm.IsExported);
        Assert.False(vm.HasExportError);
        Assert.False(vm.HasMissingWeeks);
        Assert.False(vm.IsExporting);
        Assert.False(string.IsNullOrEmpty(_settings.GetString(ExportKey)));
    }

    [Fact]
    public async Task Eksport_BezSieciIPamieci_BladBezPliku()
    {
        await SignInAsync();
        _repository.RefreshError = new HttpRequestException("offline");
        var vm = New();

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.True(vm.HasExportError);
        Assert.False(vm.IsExported);
        Assert.Empty(_files.Shared);
        Assert.Null(_settings.GetString(ExportKey));
    }

    [Fact]
    public async Task Eksport_BrakujaceTygodnie_PlikZOstrzezeniem()
    {
        await SignInAsync();
        _repository.Cached[ThisWeek] = new CachedWeek(ThisWeek, Now, [Lecture(ThisWeek)]);
        _repository.RefreshError = new HttpRequestException("offline");
        var vm = New();

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.Single(_files.Shared);
        Assert.True(vm.IsExported);
        Assert.True(vm.HasMissingWeeks);
        Assert.Equal("pl:Timetable_CalendarExportMissing", vm.MissingWeeksText);
    }

    [Fact]
    public async Task Eksport_BladUdostepniania_Komunikat()
    {
        await SignInAsync();
        _files.Error = new InvalidOperationException("share");
        var vm = New();

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.True(vm.HasExportError);
        Assert.False(vm.IsExported);
    }

    [Fact]
    public async Task Wejscie_BezEksportu_BezPrzypomnieniaIBezOdczytu()
    {
        await SignInAsync();
        var vm = New();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.False(vm.IsPlanChanged);
        Assert.Empty(_repository.Refreshes);
    }

    [Fact]
    public async Task Wejscie_PoEksporcie_PrzypomnienieGdyPlanSieZmienil()
    {
        await SignInAsync();
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = New();
        await vm.ExportCommand.ExecuteAsync(null);
        var refreshes = _repository.Refreshes.Count;

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.False(vm.IsPlanChanged);
        Assert.False(vm.IsExported);

        // Plan w pamięci zmienił się (np. odświeżenie na ekranie planu): przypomnienie, bez pobierania z USOS.
        _repository.Cached[ThisWeek] = new CachedWeek(ThisWeek, Now, [Lecture(ThisWeek), Lecture(ThisWeek, 14)]);
        await vm.LoadCommand.ExecuteAsync(null);

        Assert.True(vm.IsPlanChanged);
        Assert.Equal(refreshes, _repository.Refreshes.Count);

        // Ponowny eksport kasuje przypomnienie.
        await vm.ExportCommand.ExecuteAsync(null);
        Assert.False(vm.IsPlanChanged);
    }

    [Fact]
    public async Task Wejscie_BrakujaceTygodnieWPamieci_BezPrzypomnienia()
    {
        await SignInAsync();
        _settings.SetString(ExportKey, "2026-09-28|INNY-SKROT");
        _repository.Cached[ThisWeek] = new CachedWeek(ThisWeek, Now, [Lecture(ThisWeek)]);
        var vm = New();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.False(vm.IsPlanChanged);
    }

    [Fact]
    public async Task Eksport_DomyslnieOdDzis_BezWczesniejszychZajec()
    {
        await SignInAsync();
        var monday = Activity(ThisWeek.ToDateTime(new TimeOnly(8, 0)), ThisWeek.ToDateTime(new TimeOnly(9, 30)));
        _repository.Usos[ThisWeek] = [monday, Lecture(ThisWeek)];
        var vm = New();

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.True(vm.IsFromToday);
        Assert.True(vm.RangeOptions[0].IsSelected);
        var content = Assert.Single(_files.Shared).Content;
        Assert.DoesNotContain("20261005T080000", content);
        Assert.Contains("20261007T100000", content);
        Assert.DoesNotContain(new DateOnly(2026, 9, 28), _repository.Refreshes);
        Assert.StartsWith("2026-10-07|", _settings.GetString(ExportKey));
    }

    [Fact]
    public async Task Eksport_CalySemestr_ZajeciaOdPoczatku()
    {
        await SignInAsync();
        var monday = Activity(ThisWeek.ToDateTime(new TimeOnly(8, 0)), ThisWeek.ToDateTime(new TimeOnly(9, 30)));
        _repository.Usos[ThisWeek] = [monday, Lecture(ThisWeek)];
        var vm = New();

        vm.RangeOptions[1].IsSelected = true;
        await vm.ExportCommand.ExecuteAsync(null);

        Assert.False(vm.IsFromToday);
        Assert.False(vm.RangeOptions[0].IsSelected);
        var content = Assert.Single(_files.Shared).Content;
        Assert.Contains("20261005T080000", content);
        Assert.Contains("20261007T100000", content);
        Assert.Contains(new DateOnly(2026, 9, 28), _repository.Refreshes);
        Assert.StartsWith("2026-09-28|", _settings.GetString(ExportKey));
    }

    [Fact]
    public async Task Wejscie_KolejnegoDniaPoEksporcieOdDzis_BezFalszywegoPrzypomnienia()
    {
        await SignInAsync();
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = New();
        await vm.ExportCommand.ExecuteAsync(null);

        // Następny dzień: zajęcia z 7.10 są już za nami, ale przypomnienie porównuje plan od dnia eksportu.
        _time.Now = Now.AddDays(1);
        await vm.LoadCommand.ExecuteAsync(null);

        Assert.False(vm.IsPlanChanged);
    }

    // Schowek w pamięci.
    private sealed class FakeClipboard : IClipboardService
    {
        public List<string> Texts { get; } = [];

        public Exception? Error { get; set; }

        public Task SetTextAsync(string text)
        {
            if (Error is { } error)
            {
                return Task.FromException(error);
            }

            Texts.Add(text);
            return Task.CompletedTask;
        }
    }

    // Udostępnione pliki w pamięci.
    private sealed class FakeFileSharer : IFileSharer
    {
        public List<(string FileName, string Content, string ContentType, string Title)> Shared { get; } = [];

        public Exception? Error { get; set; }

        public Task ShareAsync(string fileName, string content, string contentType, string title)
        {
            if (Error is { } error)
            {
                return Task.FromException(error);
            }

            Shared.Add((fileName, content, contentType, title));
            return Task.CompletedTask;
        }
    }
}
