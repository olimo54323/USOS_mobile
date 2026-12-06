using System.Globalization;
using System.Resources;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using UsosMobile.App.Localization;
using UsosMobile.App.Modules;
using UsosMobile.App.Navigation;
using UsosMobile.App.Services;
using UsosMobile.App.Theming;
using UsosMobile.Core.Abstractions;
using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.Navigation;
using UsosMobile.Presentation.Theming;

namespace UsosMobile.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

#if DEBUG
		builder.Logging.AddDebug();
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

		// Moduły: konstruktor katalogu sprawdza konfigurację – błąd zatrzyma aplikację już przy starcie.
		var modules = new ModuleCatalog(AppModules.Create());
		modules.RegisterServices(builder.Services);
		builder.Services.AddSingleton(modules);
		builder.Services.AddSingleton<AppShell>();

		var app = builder.Build();

		// Rozszerzenie XAML {loc:Translate} nie dostaje zależności z DI – przekazujemy mu serwis raz, tutaj.
		TranslateExtension.Localization = app.Services.GetRequiredService<ILocalizationService>();

		return app;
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
