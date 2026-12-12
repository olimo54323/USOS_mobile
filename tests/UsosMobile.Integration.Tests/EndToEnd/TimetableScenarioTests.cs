using UsosMobile.Api.Auth;
using UsosMobile.Api.Client;
using UsosMobile.Api.Configuration;
using UsosMobile.Api.Data;
using UsosMobile.Api.OAuth;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Places;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Integration.Tests.Fakes;
using UsosMobile.Presentation.Auth;
using UsosMobile.Presentation.Sharing;
using UsosMobile.Presentation.Timetable;
using UsosMobile.Storage.Database;
using UsosMobile.Storage.Migrations;
using UsosMobile.Storage.Places;
using UsosMobile.Storage.Timetable;

namespace UsosMobile.Integration.Tests.EndToEnd;

// Test e2e etapu E4 (plan zajęć): plan z USOS i bez sieci, ukrywanie, zajęcia własne, „Modyfikuj” (z dodawaniem
// brakujących terminów i przeniesieniem jednego terminu), Kalendarz Google (subskrypcja i .ics), wylogowanie.
// Prawdziwe: AuthService, UsosDataSource (podpis, HTTPS), SQLite w pliku z migracjami, repozytoria i usługi planu,
// eksport, ViewModele planu, formularza, list ukrytych i zmodyfikowanych oraz ekranu „Kalendarz Google”.
// Fałszywe: USOS (bez sieci), zegar, schowek, udostępnianie pliku, przeglądarka, nawigacja i teksty.
// Logowanie = sesja w magazynie (samo logowanie sprawdza SignInScenarioTests); „restart” = nowe instancje
// na tym samym pliku bazy, magazynie sesji i ustawieniach.
public sealed class TimetableScenarioTests : IAsyncDisposable
{
    private static readonly UsosUniversity Polsl =
        new("polsl", "Politechnika Śląska w Gliwicach", new Uri("https://usosapi.polsl.pl/"), "KLUCZ", "SEKRET");

    // „Dziś” = środa 14.10.2026. Semestr zimowy 2026/2027 od 28.09: tygodnie 1–5 od 28.09, 5.10, 12.10, 19.10, 26.10;
    // według USOS (laboratorium „co dwa tygodnie, nieparzyste”) tydzień 1 jest nieparzysty.
    private static readonly DateTimeOffset Now = new(2026, 10, 14, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Week1 = new(2026, 9, 28);
    private static readonly DateOnly Week3 = new(2026, 10, 12);
    private static readonly DateOnly Week4 = new(2026, 10, 19);
    private static readonly DateOnly Week5 = new(2026, 10, 26);

    private readonly FakeUsosServer _server = new() { OddLabOnlyInOddWeeks = true };
    private readonly InMemoryTokenStore _tokens = new();
    private readonly InMemorySettingsStore _settings = new();
    private readonly FixedTime _time = new(Now);
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"usosmobile-e2e-timetable-{Guid.NewGuid():N}.db3");
    private readonly List<AppSession> _sessions = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var session in _sessions)
        {
            await session.DisposeAsync();
        }

        try
        {
            File.Delete(_databasePath);
        }
        catch (IOException)
        {
            // Plik tymczasowy – system go posprząta.
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // Jedno „uruchomienie aplikacji”: usługi złożone tak jak w MauiProgram i TimetableModule, ale bez MAUI.
    private sealed class AppSession : IAsyncDisposable
    {
        public AppSession(FakeUsosServer server, InMemoryTokenStore tokens, InMemorySettingsStore settings, string databasePath, TimeProvider time)
        {
            var configuration = UsosConfiguration.Valid(new UsosOptions([Polsl], Polsl));
            var http = new SingleHandlerFactory(server);
            var signer = new OAuthSigner();
            var limiter = new UsosRequestLimiter();

            Auth = new AuthService(tokens, new UsosAuthenticator(configuration, http, signer, limiter));
            Usos = new UsosDataSource(configuration, Auth, http, signer, limiter);
            Database = new AppDatabase(databasePath, new MigrationRunner(StorageMigrations.All));
            Repository = new TimetableRepository(Database, Usos, Auth, time);

            var userKey = new CurrentUserKey(Auth, Usos, settings);
            HideRules = new HideRuleService(new HideRuleRepository(Database), userKey, Auth);
            Custom = new CustomTimetableService(new CustomTimetableRepository(Database), userKey, HideRules, Auth);
            Form = new ActivityFormViewModel(
                Custom,
                new UserCoursesService(Usos, Auth),
                new PlacesCatalogService(new PlacesCatalogRepository(Database), Usos, Auth, time),
                Localization,
                Navigation,
                time);
            Timetable = new TimetableViewModel(Repository, Auth, Localization, settings, Browser, HideRules, Navigation, Custom, Form, time);
            Hidden = new HiddenRulesViewModel(HideRules, Localization);
            Modified = new ModifiedActivitiesViewModel(Custom, Localization);
            Calendar = new CalendarExportViewModel(
                Usos,
                Clipboard,
                Browser,
                Localization,
                new TimetableExportService(Repository, Custom, HideRules, settings, time),
                Files,
                settings,
                time);
        }

        public AuthService Auth { get; }

        public UsosDataSource Usos { get; }

        public AppDatabase Database { get; }

        public TimetableRepository Repository { get; }

        public HideRuleService HideRules { get; }

        public CustomTimetableService Custom { get; }

        public ActivityFormViewModel Form { get; }

        public TimetableViewModel Timetable { get; }

        public HiddenRulesViewModel Hidden { get; }

        public ModifiedActivitiesViewModel Modified { get; }

        public CalendarExportViewModel Calendar { get; }

        public FakeLocalizationService Localization { get; } = new();

        public FakeNavigationService Navigation { get; } = new();

        public RecordingBrowser Browser { get; } = new();

        public RecordingClipboard Clipboard { get; } = new();

        public RecordingFileSharer Files { get; } = new();

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class RecordingBrowser : IExternalBrowser
    {
        public List<Uri> Opened { get; } = [];

        public Task<IReadOnlyDictionary<string, string>?> AuthenticateAsync(Uri url, Uri callbackUrl, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Scenariusz nie loguje się przez przeglądarkę.");

        public Task OpenAsync(Uri url, CancellationToken cancellationToken)
        {
            Opened.Add(url);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingClipboard : IClipboardService
    {
        public List<string> Texts { get; } = [];

        public Task SetTextAsync(string text)
        {
            Texts.Add(text);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingFileSharer : IFileSharer
    {
        public List<(string FileName, string Content)> Shared { get; } = [];

        public Task ShareAsync(string fileName, string content, string contentType, string title)
        {
            Shared.Add((fileName, content));
            return Task.CompletedTask;
        }
    }

    // Start aplikacji z zapisaną sesją USOS (po wcześniejszym zalogowaniu).
    private async Task<AppSession> StartSignedInAsync()
    {
        await _tokens.SaveAsync(new UsosSession("polsl", new AccessToken(FakeUsosServer.AccessToken, FakeUsosServer.AccessSecret)));
        var session = new AppSession(_server, _tokens, _settings, _databasePath, _time);
        _sessions.Add(session);
        await session.Auth.InitializeAsync();
        Assert.True(session.Auth.IsSignedIn);
        return session;
    }

    private static async Task GoToWeekAsync(TimetableViewModel timetable, DateOnly monday)
    {
        while (timetable.WeekMonday < monday)
        {
            await timetable.NextCommand.ExecuteAsync(null);
        }

        while (timetable.WeekMonday > monday)
        {
            await timetable.PreviousCommand.ExecuteAsync(null);
        }
    }

    private static TimetableItemViewModel Single(TimetableViewModel timetable, string classTypeId) =>
        timetable.Items.Single(item => item.Activity.ClassTypeId == classTypeId && item.Activity.CustomActivityId is null);

    private static DateTime At(DateOnly monday, int dayOffset, int hour, int minute = 0) =>
        monday.AddDays(dayOffset).ToDateTime(new TimeOnly(hour, minute));

    [Fact]
    public async Task Plan_ZUsos_ParzystoscZUsos_PoRestarcieBezSieciTenSamPlan()
    {
        var app = await StartSignedInAsync();
        var timetable = app.Timetable;

        await timetable.LoadCommand.ExecuteAsync(null);

        Assert.Equal(Week3, timetable.WeekMonday);
        Assert.Equal(
            new (DateTime, string?)[] { (At(Week3, 2, 10), "WYK"), (At(Week3, 3, 12), "LAB") },
            timetable.Items.Select(i => (i.Activity.Start, i.Activity.ClassTypeId)));
        Assert.Equal((3, WeekParity.Odd, ParitySource.Usos), (timetable.WeekNumber, timetable.Parity, timetable.ParitySource));
        Assert.False(timetable.CanChangeParity);
        Assert.False(timetable.IsOffline);

        // Restart bez sieci: plan z bazy, odświeżenie się nie udaje – komunikat o pracy offline.
        _server.Offline = true;
        var offline = await StartSignedInAsync();
        await offline.Timetable.LoadCommand.ExecuteAsync(null);
        await offline.Timetable.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(
            timetable.Items.Select(i => (i.Activity.Start, i.Activity.ClassTypeId)),
            offline.Timetable.Items.Select(i => (i.Activity.Start, i.Activity.ClassTypeId)));
        Assert.True(offline.Timetable.IsOffline);
        Assert.Equal(ParitySource.Usos, offline.Timetable.ParitySource);
    }

    [Fact]
    public async Task Ukryj_WykladTygodnieNieparzyste_LaboratoriumZostaje_PoRestarcieIPrzywroceniu()
    {
        var app = await StartSignedInAsync();
        var timetable = app.Timetable;
        await timetable.LoadCommand.ExecuteAsync(null);

        // „Ukryj…” na wykładzie: od dnia, typ zajęć z przedmiotu, tylko tygodnie nieparzyste.
        timetable.OpenItemCommand.Execute(Single(timetable, "WYK"));
        timetable.StartHideCommand.Execute(null);
        var editor = Assert.IsType<HideRuleEditor>(timetable.HideEditor);
        editor.WhenOptions[1].IsSelected = true;
        editor.TargetOptions.Single(o => o.Title == "pl:Timetable_HideTarget_ClassType").IsSelected = true;
        editor.ParityOptions[1].IsSelected = true;
        await timetable.ConfirmHideCommand.ExecuteAsync(null);

        Assert.Null(timetable.HideEditor);
        Assert.True(Single(timetable, "WYK").IsHidden);
        Assert.False(Single(timetable, "LAB").IsHidden);
        Assert.Single(timetable.Layout.Blocks);

        // „Pokaż ukryte” – ukryty wykład znowu na siatce.
        timetable.ToggleShowHiddenCommand.Execute(null);
        Assert.Equal(2, timetable.Layout.Blocks.Count);
        timetable.ToggleShowHiddenCommand.Execute(null);

        // Tydzień parzysty bez ukrycia, następny nieparzysty znowu z ukryciem.
        await GoToWeekAsync(timetable, Week4);
        Assert.False(Single(timetable, "WYK").IsHidden);
        await GoToWeekAsync(timetable, Week5);
        Assert.True(Single(timetable, "WYK").IsHidden);
        Assert.False(Single(timetable, "LAB").IsHidden);

        await app.Hidden.LoadCommand.ExecuteAsync(null);
        Assert.Single(app.Hidden.Items);

        // Restart: reguła z bazy; „Przywróć” na liście ukrytych – wykład wraca.
        var restarted = await StartSignedInAsync();
        await restarted.Timetable.LoadCommand.ExecuteAsync(null);
        Assert.True(Single(restarted.Timetable, "WYK").IsHidden);

        await restarted.Hidden.LoadCommand.ExecuteAsync(null);
        await restarted.Hidden.RestoreCommand.ExecuteAsync(Assert.Single(restarted.Hidden.Items));
        await restarted.Timetable.LoadCommand.ExecuteAsync(null);

        Assert.Empty(restarted.Hidden.Items);
        Assert.False(Single(restarted.Timetable, "WYK").IsHidden);
    }

    [Fact]
    public async Task ZajeciaWlasne_TygodnieNieparzyste_WTygodniach1i3i5()
    {
        var app = await StartSignedInAsync();
        var timetable = app.Timetable;
        await timetable.LoadCommand.ExecuteAsync(null);

        await timetable.AddActivityCommand.ExecuteAsync(null);
        var form = app.Form;
        form.OwnTitle = "Konsultacje projektowe";
        form.Date = new DateTime(2026, 9, 30);
        form.StartTime = new TimeSpan(16, 0, 0);
        form.EndTime = new TimeSpan(17, 0, 0);
        form.RepeatOptions[2].IsSelected = true;
        await form.SaveCommand.ExecuteAsync(null);

        Assert.False(form.HasValidationMessage);
        Assert.False(form.HasError);
        Assert.Single((await app.Custom.GetAsync(Ct)).Activities);

        var weeksWithCustom = new List<int>();
        for (var monday = Week1; monday <= Week5; monday = monday.AddDays(7))
        {
            await GoToWeekAsync(timetable, monday);
            if (timetable.Items.Any(i => i.Activity.Kind == ActivityKind.Custom))
            {
                weeksWithCustom.Add(timetable.WeekNumber);
                Assert.Equal(At(monday, 2, 16), timetable.Items.Single(i => i.Activity.Kind == ActivityKind.Custom).Activity.Start);
            }
        }

        Assert.Equal(new[] { 1, 3, 5 }, weeksWithCustom);
    }

    [Fact]
    public async Task Modyfikuj_LaboratoriumCoTydzien_JedenTerminPrzeniesiony_ListaIPrzywrocenie()
    {
        var app = await StartSignedInAsync();
        var timetable = app.Timetable;
        await timetable.LoadCommand.ExecuteAsync(null);

        // „Modyfikuj” laboratorium (w USOS co dwa tygodnie): co tydzień, 14:00–15:30, dla wszystkich terminów.
        timetable.OpenItemCommand.Execute(Single(timetable, "LAB"));
        await timetable.EditSelectedCommand.ExecuteAsync(null);
        var form = app.Form;
        form.StartTime = new TimeSpan(14, 0, 0);
        form.EndTime = new TimeSpan(15, 30, 0);
        form.WeeksOptions[1].IsSelected = true;
        await form.ApplyAllCommand.ExecuteAsync(null);
        Assert.False(form.HasValidationMessage);

        await timetable.LoadCommand.ExecuteAsync(null);
        Assert.Equal(At(Week3, 3, 14), Single(timetable, "LAB").Activity.Start);

        // Tydzień parzysty: w USOS bez laboratorium – termin dodany ze zmianą.
        await GoToWeekAsync(timetable, Week4);
        var added = Single(timetable, "LAB");
        Assert.Equal((At(Week4, 3, 14), At(Week4, 3, 15, 30)), (added.Activity.Start, added.Activity.End));
        Assert.True(added.IsModified);

        // Jeden termin wykładu przeniesiony ze środy na piątek.
        timetable.OpenItemCommand.Execute(Single(timetable, "WYK"));
        await timetable.EditSelectedCommand.ExecuteAsync(null);
        form.Date = At(Week4, 4, 0);
        await form.ApplyOneCommand.ExecuteAsync(null);
        await timetable.LoadCommand.ExecuteAsync(null);
        Assert.Equal(At(Week4, 4, 10), Single(timetable, "WYK").Activity.Start);

        // „Zmodyfikowane zajęcia”: obie zmiany; przywrócenie zmiany laboratorium usuwa dodany termin.
        await app.Modified.LoadCommand.ExecuteAsync(null);
        Assert.Equal(2, app.Modified.Items.Count);
        var labChange = app.Modified.Items.Single(i => i.Change.Scope == OverrideScope.Group);
        Assert.True(labChange.Change.FillsGaps);

        await app.Modified.RestoreCommand.ExecuteAsync(labChange);
        await timetable.LoadCommand.ExecuteAsync(null);

        Assert.DoesNotContain(timetable.Items, i => i.Activity.ClassTypeId == "LAB");
        Assert.Equal(At(Week4, 4, 10), Single(timetable, "WYK").Activity.Start);
        Assert.Equal(OverrideScope.Occurrence, Assert.Single(app.Modified.Items).Change.Scope);
    }

    [Fact]
    public async Task KalendarzGoogle_SubskrypcjaIEksportIcs_BezUkrytych_ZWlasnymi_ZPrzypomnieniem()
    {
        var app = await StartSignedInAsync();
        await app.Timetable.LoadCommand.ExecuteAsync(null);
        var lectureWeek3 = Single(app.Timetable, "WYK").Activity;
        await app.HideRules.AddAsync(HideRule.For(lectureWeek3, HideTarget.Occurrence), Ct);
        await app.Custom.SaveActivityAsync(
            new CustomActivity(
                new LocalizedText("Konsultacje", "Consultations"),
                CustomActivityType.Consultation,
                new RecurrenceRule(RepeatKind.Once, new DateOnly(2026, 10, 16), null),
                new TimeOnly(12, 0),
                new TimeOnly(13, 0)),
            Ct);
        var calendar = app.Calendar;

        // Subskrypcja: link webcal w schowku.
        await calendar.CopyLinkCommand.ExecuteAsync(null);
        Assert.Equal(new[] { FakeUsosServer.ShareUrl }, app.Clipboard.Texts);

        // Eksport całego semestru.
        calendar.RangeOptions[1].IsSelected = true;
        await calendar.ExportCommand.ExecuteAsync(null);

        Assert.True(calendar.IsExported);
        Assert.False(calendar.HasMissingWeeks);
        var (fileName, ics) = Assert.Single(app.Files.Shared);
        Assert.Equal("plan-2026-Z.ics", fileName);
        Assert.Contains("DTSTART;TZID=Europe/Warsaw:20260930T100000", ics);
        Assert.Contains("DTSTART;TZID=Europe/Warsaw:20261021T100000", ics);
        Assert.DoesNotContain("20261014T100000", ics);
        Assert.Contains("DTSTART;TZID=Europe/Warsaw:20261016T120000", ics);
        Assert.Contains("SUMMARY:Konsultacje", ics);

        // Wejście na ekran: plan bez zmian – bez przypomnienia; po ukryciu kolejnych zajęć – przypomnienie.
        await calendar.LoadCommand.ExecuteAsync(null);
        Assert.False(calendar.IsPlanChanged);

        await GoToWeekAsync(app.Timetable, Week4);
        await app.HideRules.AddAsync(HideRule.For(Single(app.Timetable, "WYK").Activity, HideTarget.Occurrence), Ct);
        await calendar.LoadCommand.ExecuteAsync(null);
        Assert.True(calendar.IsPlanChanged);

        // Eksport od dziś: bez zajęć sprzed 14.10.
        calendar.RangeOptions[0].IsSelected = true;
        await calendar.ExportCommand.ExecuteAsync(null);
        var fromToday = app.Files.Shared[^1].Content;
        Assert.DoesNotContain("20260930T100000", fromToday);
        Assert.DoesNotContain("20261021T100000", fromToday);
        Assert.Contains("DTSTART;TZID=Europe/Warsaw:20261028T100000", fromToday);
        Assert.False(calendar.IsPlanChanged);
    }

    [Fact]
    public async Task Wylogowanie_CzysciPlan_RegulyIZajeciaWlasneWracajaPoZalogowaniu()
    {
        var app = await StartSignedInAsync();
        await app.Timetable.LoadCommand.ExecuteAsync(null);
        await app.HideRules.AddAsync(HideRule.For(Single(app.Timetable, "WYK").Activity, HideTarget.Group), Ct);
        await app.Custom.SaveActivityAsync(
            new CustomActivity(
                new LocalizedText("Konsultacje", "Consultations"),
                CustomActivityType.Consultation,
                new RecurrenceRule(RepeatKind.Weekly, new DateOnly(2026, 10, 16), null),
                new TimeOnly(12, 0),
                new TimeOnly(13, 0)),
            Ct);

        await app.Auth.SignOutAsync();

        Assert.False(app.Auth.IsSignedIn);
        Assert.Empty(app.Timetable.Items);
        Assert.Null(await app.Repository.GetCachedWeekAsync(Week3, Ct));
        Assert.Empty((await app.Custom.GetAsync(Ct)).Activities);
        Assert.Empty(await app.HideRules.GetAsync(Ct));

        // Ponowne zalogowanie tej samej osoby: plan z USOS, reguły i zajęcia własne z bazy.
        var again = await StartSignedInAsync();
        await again.Timetable.LoadCommand.ExecuteAsync(null);

        Assert.Single(await again.HideRules.GetAsync(Ct));
        Assert.Single((await again.Custom.GetAsync(Ct)).Activities);
        Assert.True(Single(again.Timetable, "WYK").IsHidden);
        Assert.Contains(again.Timetable.Items, i => i.Activity.Kind == ActivityKind.Custom);
    }
}
