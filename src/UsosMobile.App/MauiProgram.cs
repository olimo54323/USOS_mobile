using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using UsosMobile.App.Services;
using UsosMobile.Core.Abstractions;
using UsosMobile.Core.Settings;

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

		return builder.Build();
	}
}
