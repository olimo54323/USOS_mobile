using Microsoft.Extensions.DependencyInjection;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.Timetable;

namespace UsosMobile.App.Modules.Timetable;

// Moduł planu zajęć (zakładka „Plan”).
public sealed class TimetableModule : IFeatureModule
{
	public string Id => "timetable";

	public IReadOnlyList<NavigationEntry> NavigationEntries { get; } =
	[
		new("timetable", "Nav_Timetable", typeof(TimetablePage), NavigationPlacement.Tab, Order: 10, Icon: "calendar_month.png", RequiresSignIn: true),
	];

	public void RegisterServices(IServiceCollection services)
	{
		// Strona przejściowa: nowa instancja przy każdym utworzeniu przez Shell.
		services.AddTransient<TimetablePage>();
		// Singleton: ViewModel nasłuchuje zmiany języka i logowania przez cały czas życia aplikacji
		// i pamięta pokazywany tydzień między wejściami na zakładkę.
		services.AddSingleton<TimetableViewModel>();
	}
}
