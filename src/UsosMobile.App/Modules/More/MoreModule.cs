using Microsoft.Extensions.DependencyInjection;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.More;

namespace UsosMobile.App.Modules.More;

// Zakładka „Więcej”: lista pozycji innych modułów (np. Ustawienia, Ludzie).
public sealed class MoreModule : IFeatureModule
{
	public string Id => "more";

	public IReadOnlyList<NavigationEntry> NavigationEntries { get; } =
	[
		new("more", "Nav_More", typeof(MorePage), NavigationPlacement.Tab, Order: 100, Icon: "more_horiz.png"),
	];

	public void RegisterServices(IServiceCollection services)
	{
		// Strona przejściowa: nowa instancja przy każdym utworzeniu przez Shell.
		services.AddTransient<MorePage>();
		// Singleton: ViewModel nasłuchuje zmiany języka przez cały czas życia aplikacji.
		services.AddSingleton<MoreViewModel>();
	}
}
