using Microsoft.Extensions.DependencyInjection;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.Settings;

namespace UsosMobile.App.Modules.Settings;

// Moduł ustawień: pozycja w zakładce „Więcej” (motyw, kolory, język).
public sealed class SettingsModule : IFeatureModule
{
	public string Id => "settings";

	public IReadOnlyList<NavigationEntry> NavigationEntries { get; } =
	[
		new("settings", "Nav_Settings", typeof(SettingsPage), NavigationPlacement.More, Order: 900),
	];

	public void RegisterServices(IServiceCollection services)
	{
		services.AddTransient<SettingsPage>();
		// Singleton: ViewModel nasłuchuje zmiany języka przez cały czas życia aplikacji.
		services.AddSingleton<SettingsViewModel>();
	}
}
