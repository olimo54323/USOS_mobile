using Microsoft.Extensions.DependencyInjection;
using UsosMobile.Presentation.Modularity;

namespace UsosMobile.App.Modules.Rooms;

// Moduł wyszukiwarki sal (zakładka „Sale”).
public sealed class RoomsModule : IFeatureModule
{
	public string Id => "rooms";

	public IReadOnlyList<NavigationEntry> NavigationEntries { get; } =
	[
		new("rooms", "Nav_Rooms", typeof(RoomsPage), NavigationPlacement.Tab, Order: 30, Icon: "meeting_room.png", RequiresSignIn: true),
	];

	public void RegisterServices(IServiceCollection services)
	{
		// Strona przejściowa: nowa instancja przy każdym utworzeniu przez Shell.
		services.AddTransient<RoomsPage>();
	}
}
