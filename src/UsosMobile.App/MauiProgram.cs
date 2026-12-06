using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using UsosMobile.App.Modules;
using UsosMobile.App.Services;
using UsosMobile.App.Theming;
using UsosMobile.Core.Abstractions;
using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Modularity;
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

		// Moduły: konstruktor katalogu sprawdza konfigurację – błąd zatrzyma aplikację już przy starcie.
		var modules = new ModuleCatalog(AppModules.Create());
		modules.RegisterServices(builder.Services);
		builder.Services.AddSingleton(modules);
		builder.Services.AddSingleton<AppShell>();

		return builder.Build();
	}
}
