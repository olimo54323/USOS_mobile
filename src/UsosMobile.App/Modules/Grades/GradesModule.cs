using Microsoft.Extensions.DependencyInjection;
using UsosMobile.Presentation.Modularity;

namespace UsosMobile.App.Modules.Grades;

// Moduł ocen, przedmiotów i średnich (zakładka „Oceny”).
public sealed class GradesModule : IFeatureModule
{
	public string Id => "grades";

	public IReadOnlyList<NavigationEntry> NavigationEntries { get; } =
	[
		new("grades", "Nav_Grades", typeof(GradesPage), NavigationPlacement.Tab, Order: 20, Icon: "school.png", RequiresSignIn: true),
	];

	public void RegisterServices(IServiceCollection services)
	{
		// Strona przejściowa: nowa instancja przy każdym utworzeniu przez Shell.
		services.AddTransient<GradesPage>();
	}
}
