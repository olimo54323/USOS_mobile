using SQLite;
using UsosMobile.Api.Configuration;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Settings;
using UsosMobile.Integration.Tests.Fakes;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.More;
using UsosMobile.Presentation.Settings;
using UsosMobile.Presentation.Theming;
using UsosMobile.Storage.Database;
using UsosMobile.Storage.Migrations;
using static UsosMobile.Integration.Tests.Fakes.FakeModule;

namespace UsosMobile.Integration.Tests.EndToEnd;

// Test e2e etapu E1: pierwsze uruchomienie → zmiana ustawień → restart. Prawdziwe klasy Core,
// Presentation, Storage i Api; fałszywe są tylko usługi MAUI. „Restart” = nowe instancje wszystkiego
// na tym samym magazynie ustawień i tym samym pliku bazy.
// Kontener DI i strony MAUI sprawdza aplikacja przy starcie (ValidateOnBuild w Debug) i scenariusz ręczny.
public sealed class FirstRunScenarioTests : IAsyncDisposable
{
    private readonly InMemorySettingsStore _store = new();
    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"usosmobile-e2e-{Guid.NewGuid():N}.db3");
    private readonly List<AppSession> _sessions = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var session in _sessions)
        {
            await session.DisposeAsync();
        }

        if (File.Exists(_databasePath))
        {
            File.Delete(_databasePath);
        }
    }

    // Jedno „uruchomienie aplikacji”: usługi złożone tak jak w MauiProgram, ale bez MAUI.
    private sealed class AppSession : IAsyncDisposable
    {
        public AppSession(InMemorySettingsStore store, string databasePath)
        {
            Settings = new SettingsService(store);
            Database = new AppDatabase(databasePath, new MigrationRunner(StorageMigrations.All));
            Catalog = new ModuleCatalog(
            [
                new FakeModule("timetable", Tab("timetable")),
                new FakeModule("about", MoreEntry("about", order: 20)),
                new FakeModule("settings", MoreEntry("settings", order: 10)),
            ]);
            SettingsViewModel = new SettingsViewModel(Settings, Theme, Localization);
            MoreViewModel = new MoreViewModel(Catalog, Localization, Navigation, Auth, new FakeUniversityDirectory(), new UnusedUsosDataSource());
        }

        // Gość: scenariusz nie loguje się do USOS (logowanie sprawdza SignInFlowTests).
        public AuthService Auth { get; } = new(new InMemoryTokenStore(), new UnusedAuthorizationFlow());

        public SettingsService Settings { get; }

        public FakeThemeService Theme { get; } = new();

        public FakeLocalizationService Localization { get; } = new();

        public FakeNavigationService Navigation { get; } = new();

        public AppDatabase Database { get; }

        public ModuleCatalog Catalog { get; }

        public SettingsViewModel SettingsViewModel { get; }

        public MoreViewModel MoreViewModel { get; }

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }

    private AppSession Start()
    {
        var session = new AppSession(_store, _databasePath);
        _sessions.Add(session);
        return session;
    }

    private static string SelectedKey(IReadOnlyList<SelectableOption> options) =>
        Assert.Single(options, o => o.IsSelected).TitleKey;

    private static int GreenIndex => ColorPresets.All.ToList().FindIndex(p => p.Id == ColorPresets.GreenId);

    [Fact]
    public async Task ChangeSettings_ThenRestart_KeepsChoicesWithoutSavingOnOpen()
    {
        // Uruchomienie 1: wartości domyślne, użytkownik zmienia wszystkie trzy ustawienia.
        var first = Start();
        Assert.Equal("Theme_System", SelectedKey(first.SettingsViewModel.ThemeOptions));
        Assert.Equal("Language_System", SelectedKey(first.SettingsViewModel.LanguageOptions));

        first.SettingsViewModel.ThemeOptions[(int)ThemeMode.Dark].IsSelected = true;
        first.SettingsViewModel.PresetOptions[GreenIndex].IsSelected = true;
        first.SettingsViewModel.LanguageOptions[(int)AppLanguage.English].IsSelected = true;

        Assert.Equal((ThemeMode.Dark, ColorPresets.GreenId), first.Theme.Calls[^1]);
        Assert.Equal(AppLanguage.English, Assert.Single(first.Localization.Calls));
        await first.DisposeAsync();
        _sessions.Remove(first);
        var savedValues = new Dictionary<string, string>(_store.Values);

        // Uruchomienie 2: ekran ustawień pokazuje zapisane wybory, a samo otwarcie niczego nie zmienia.
        var second = Start();

        Assert.Equal(
            new AppSettings { Theme = ThemeMode.Dark, Language = AppLanguage.English, ColorPresetId = ColorPresets.GreenId },
            second.Settings.Load());
        Assert.Equal("Theme_Dark", SelectedKey(second.SettingsViewModel.ThemeOptions));
        Assert.Equal("Language_English", SelectedKey(second.SettingsViewModel.LanguageOptions));
        Assert.Equal(ColorPresets.Find(ColorPresets.GreenId).NameKey, SelectedKey(second.SettingsViewModel.PresetOptions));
        Assert.Equal(savedValues, _store.Values);
        Assert.Empty(second.Theme.Calls);
        Assert.Empty(second.Localization.Calls);
    }

    [Fact]
    public async Task Database_IsMigratedOnFirstRunAndUntouchedAfterRestart()
    {
        var first = Start();
        await first.Database.GetConnectionAsync(TestContext.Current.CancellationToken);
        await first.DisposeAsync();
        _sessions.Remove(first);
        var historyAfterFirstRun = await ReadVersionHistoryAsync();

        var second = Start();
        var connection = await second.Database.GetConnectionAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new MigrationRunner(StorageMigrations.All).LatestVersion,
            await MigrationRunner.GetVersionAsync(connection));
        // Te same wpisy (z tym samym czasem wykonania): migracje nie biegły drugi raz.
        Assert.Equal(historyAfterFirstRun, await ReadVersionHistoryAsync());
    }

    [Fact]
    public async Task MoreTab_FollowsLanguageChangeFromSettingsAndNavigates()
    {
        var session = Start();
        Assert.Equal(new[] { "settings", "about" }, session.MoreViewModel.Items.Select(i => i.Route));
        Assert.Equal("pl:Key_settings", session.MoreViewModel.Items[0].Title);

        // Zmiana języka na ekranie ustawień odświeża pozycje „Więcej” bez restartu.
        session.SettingsViewModel.LanguageOptions[(int)AppLanguage.English].IsSelected = true;
        await session.MoreViewModel.OpenCommand.ExecuteAsync(session.MoreViewModel.Items[1]);

        Assert.Equal("en:Key_settings", session.MoreViewModel.Items[0].Title);
        Assert.Equal(new[] { "about" }, session.Navigation.Routes);
    }

    // Wzorzec konfiguracji z repo (to, co dostaje osoba klonująca repo): aplikacja startuje,
    // a jedyne braki to klucz i sekret do uzupełnienia (szczegóły wzorca: UsosOptionsReaderTests).
    [Fact]
    public void ExampleUsosConfiguration_OnlyKeysMissing()
    {
        var json = File.ReadAllText(Path.Combine(
            FindRepositoryRoot(), "src", "UsosMobile.App", "appsettings.secrets.example.json"));

        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
        var result = UsosOptionsReader.Read(stream);

        Assert.False(result.IsValid);
        Assert.Equal(2, result.Errors.Count);
        Assert.All(result.Errors, e => Assert.Contains("Consumer", e));
    }

    private async Task<List<string>> ReadVersionHistoryAsync()
    {
        var connection = new SQLiteAsyncConnection(_databasePath);
        try
        {
            return await connection.QueryScalarsAsync<string>(
                "SELECT version || '|' || description || '|' || applied_at FROM schema_version ORDER BY version");
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    // Katalog z USOS_mobile.slnx, szukany w górę od katalogu z testami (bin/...).
    private static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "USOS_mobile.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Nie znaleziono katalogu repozytorium (USOS_mobile.slnx).");
    }
}
