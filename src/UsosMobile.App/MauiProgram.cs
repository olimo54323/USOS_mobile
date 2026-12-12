using System.Globalization;
using System.Resources;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Authentication;
using Microsoft.Maui.Storage;
using Syncfusion.Maui.Toolkit.Hosting;
using UsosMobile.Api;
using UsosMobile.Api.Configuration;
using UsosMobile.App.Localization;
using UsosMobile.App.Modules;
using UsosMobile.App.Navigation;
using UsosMobile.App.Services;
using UsosMobile.App.Theming;
using UsosMobile.Core.Abstractions;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Places;
using UsosMobile.Core.Settings;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Presentation.Auth;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.Navigation;
using UsosMobile.Presentation.Sharing;
using UsosMobile.Presentation.Theming;
using UsosMobile.Storage.Database;
using UsosMobile.Storage.Migrations;
using UsosMobile.Storage.Places;
using UsosMobile.Storage.Timetable;

namespace UsosMobile.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			// Kontrolki Syncfusion Toolkit (Shimmer, BottomSheet, SegmentedControl) – rejestracja ich handlerów.
			.ConfigureSyncfusionToolkit()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

#if DEBUG
		builder.Logging.AddDebug();

		// Sprawdzenie kontenera przy starcie: brak rejestracji zależności dowolnej usługi lub strony
		// (np. nowego modułu) zatrzyma aplikację od razu z czytelnym wyjątkiem, a nie dopiero po wejściu
		// na tę stronę. Rejestracje przez fabrykę (lambda) nie są sprawdzane. Tylko Debug – spowalnia start.
		builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions
		{
			ValidateOnBuild = true,
			ValidateScopes = true,
		}));
#endif

		// Ustawienia użytkownika: Preferences (MAUI) → magazyn klucz–tekst → SettingsService (Core).
		builder.Services.AddSingleton(Preferences.Default);
		builder.Services.AddSingleton<ISettingsStore, PreferencesSettingsStore>();
		builder.Services.AddSingleton<SettingsService>();

		// Motyw: jeden obiekt na całą aplikację, bo pamięta bieżący słownik kolorów.
		builder.Services.AddSingleton<IThemeService, MauiThemeService>();

		// Lokalizacja: język telefonu odczytany teraz, zanim aplikacja zmieni kulturę procesu
		// (potrzebny później dla ustawienia „Systemowy”).
		var systemCulture = CultureInfo.CurrentUICulture;
		builder.Services.AddSingleton<ILocalizationService>(_ => new LocalizationService(
			new ResourceManager("UsosMobile.App.Resources.Strings.Strings", typeof(App).Assembly),
			systemCulture,
			ApplyCulture));

		builder.Services.AddSingleton<INavigationService, ShellNavigationService>();

		// Konfiguracja USOS z wbudowanego pliku sekretów. Brak pliku to brak zasobu (null):
		// aplikacja działa dalej, a błędy trafiają do logu po zbudowaniu kontenera.
		// Wydanie z CI ma plik zaciemniony (.bin), build lokalny – zwykły JSON.
		UsosConfiguration usos;
		var assembly = typeof(App).Assembly;
		using (var obfuscated = assembly.GetManifestResourceStream(UsosSecretsObfuscatedResource))
		using (var secrets = obfuscated is null ? assembly.GetManifestResourceStream(UsosSecretsResource) : null)
		{
			usos = obfuscated is not null ? UsosSecretsObfuscation.Read(obfuscated) : UsosOptionsReader.Read(secrets);
		}
		builder.Services.AddSingleton(usos);

		// Klient USOS API: podpis OAuth, wspólny limit zapytań, HttpClient z IHttpClientFactory.
		builder.Services.AddUsosApi();

		// Logowanie: sesja w SecureStorage (szyfrowana kluczem z Android Keystore) → SecretTokenStore (Core)
		// → AuthService; strona zgody USOS w karcie przeglądarki, powrót (AuthCallback.Url) odbiera
		// WebAuthenticationCallbackActivity i przekazuje do BrowserAuthSession (tylko w pamięci).
		builder.Services.AddSingleton(SecureStorage.Default);
		builder.Services.AddSingleton<ISecretStore, MauiSecretStore>();
		builder.Services.AddSingleton<ITokenStore, SecretTokenStore>();
		builder.Services.AddSingleton<AuthService>();
		builder.Services.AddSingleton<BrowserAuthSession>();
		builder.Services.AddSingleton(Browser.Default);
		builder.Services.AddSingleton<IExternalBrowser, MauiExternalBrowser>();
		builder.Services.AddSingleton(Clipboard.Default);
		builder.Services.AddSingleton<IClipboardService, MauiClipboardService>();
		builder.Services.AddSingleton(Share.Default);
		builder.Services.AddSingleton(FileSystem.Current);
		builder.Services.AddSingleton<IFileSharer, MauiFileSharer>();
		builder.Services.AddSingleton<SignInCoordinator>();
		// Bramka: zakładki wymagające logowania i przejścia między ekranem logowania a aplikacją.
		builder.Services.AddSingleton<AuthGate>();

		// Baza SQLite w prywatnym katalogu aplikacji. Konstruktor MigrationRunner sprawdza numerację
		// migracji od razu; same migracje biegną przy pierwszym użyciu bazy.
		var migrations = new MigrationRunner(StorageMigrations.All);
		builder.Services.AddSingleton(_ => new AppDatabase(
			// Pełna nazwa: w MAUI „Path” bywa niejednoznaczne (Microsoft.Maui.Controls.Shapes.Path).
			System.IO.Path.Combine(FileSystem.AppDataDirectory, DatabaseFileName), migrations));

		// Plan zajęć „najpierw cache”: tygodnie z USOS w SQLite, czyszczone po wylogowaniu i wygaśnięciu sesji.
		builder.Services.AddSingleton<ITimetableRepository, TimetableRepository>();

		// Reguły ukrycia zajęć: w SQLite pod kluczem osoby (uczelnia/użytkownik), zostają po wylogowaniu.
		builder.Services.AddSingleton<IHideRuleRepository, HideRuleRepository>();
		builder.Services.AddSingleton<CurrentUserKey>();
		builder.Services.AddSingleton<HideRuleService>();

		// Zajęcia własne i zmiany terminów („Modyfikuj”): w SQLite pod kluczem osoby, zostają po wylogowaniu.
		builder.Services.AddSingleton<ICustomTimetableRepository, CustomTimetableRepository>();
		builder.Services.AddSingleton<CustomTimetableService>();

		// Eksport semestru do pliku .ics (plan złożony jak na ekranie planu).
		builder.Services.AddSingleton<TimetableExportService>();

		// Formularz zajęć: przedmioty osoby (z USOS raz na sesję) i katalog wydziałów, budynków i sal (w SQLite).
		builder.Services.AddSingleton<UserCoursesService>();
		builder.Services.AddSingleton<IPlacesCatalogRepository, PlacesCatalogRepository>();
		builder.Services.AddSingleton<PlacesCatalogService>();

		// Moduły: konstruktor katalogu sprawdza konfigurację – błąd zatrzyma aplikację już przy starcie.
		var modules = new ModuleCatalog(AppModules.Create());
		modules.RegisterServices(builder.Services);
		builder.Services.AddSingleton(modules);
		builder.Services.AddSingleton<AppShell>();

		var app = builder.Build();

		// Klucz osoby tworzony od razu: musi śledzić wylogowanie od startu, inaczej zapamiętany klucz poprzedniej
		// osoby przetrwałby wylogowanie wykonane, zanim ktoś otworzy plan.
		app.Services.GetRequiredService<CurrentUserKey>();

		// Rozszerzenie XAML {loc:Translate} nie dostaje zależności z DI – przekazujemy mu serwis raz, tutaj.
		TranslateExtension.Localization = app.Services.GetRequiredService<ILocalizationService>();

		LogUsosConfiguration(app.Services.GetRequiredService<ILoggerFactory>(), usos);

		return app;
	}

	private const string DatabaseFileName = "usosmobile.db3";

	// Nazwa zasobu z UsosMobile.App.csproj (EmbeddedResource, LogicalName).
	private const string UsosSecretsResource = "UsosMobile.App.appsettings.secrets.json";
	private const string UsosSecretsObfuscatedResource = "UsosMobile.App.appsettings.secrets.bin";

	// Opcje logujemy przez ToString() z maskowaniem: adres jest widoczny, klucz i sekret nie.
	private static void LogUsosConfiguration(ILoggerFactory loggerFactory, UsosConfiguration usos)
	{
		var logger = loggerFactory.CreateLogger("UsosMobile.App.Configuration");

		if (usos.IsValid)
		{
			logger.LogInformation("Konfiguracja USOS wczytana: {Options}", usos.Options);
		}
		else
		{
			logger.LogWarning("Brak poprawnej konfiguracji USOS: {Errors}", string.Join(" ", usos.Errors));
		}
	}

	// Kultura procesu: teksty z .resx, a także formaty dat i liczb, w języku aplikacji.
	// Default* obejmuje też wątki tworzone później (np. zadania w tle).
	private static void ApplyCulture(CultureInfo culture)
	{
		CultureInfo.CurrentCulture = culture;
		CultureInfo.CurrentUICulture = culture;
		CultureInfo.DefaultThreadCurrentCulture = culture;
		CultureInfo.DefaultThreadCurrentUICulture = culture;
	}
}
