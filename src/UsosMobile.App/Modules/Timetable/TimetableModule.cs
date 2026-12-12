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
		// Lista ukrytych zajęć – otwierana z menu ⋮ planu (sama trasa).
		new(TimetableRoutes.HiddenRules, "Timetable_HiddenTitle", typeof(HiddenRulesPage), NavigationPlacement.RouteOnly, Order: 10, RequiresSignIn: true),
		// Formularz zajęć – otwierany z „+” i ze szczegółów zajęć (sama trasa).
		new(TimetableRoutes.ActivityForm, "Timetable_FormAddTitle", typeof(ActivityFormPage), NavigationPlacement.RouteOnly, Order: 20, RequiresSignIn: true),
		// Kalendarz Google – otwierany z menu ⋮ planu (sama trasa).
		new(TimetableRoutes.CalendarExport, "Timetable_CalendarTitle", typeof(CalendarExportPage), NavigationPlacement.RouteOnly, Order: 30, RequiresSignIn: true),
		// Lista zmienionych zajęć – otwierana z menu ⋮ planu (sama trasa).
		new(TimetableRoutes.ModifiedActivities, "Timetable_ModifiedTitle", typeof(ModifiedActivitiesPage), NavigationPlacement.RouteOnly, Order: 40, RequiresSignIn: true),
	];

	public void RegisterServices(IServiceCollection services)
	{
		// Strona przejściowa: nowa instancja przy każdym utworzeniu przez Shell.
		services.AddTransient<TimetablePage>();
		// Singleton: ViewModel nasłuchuje zmiany języka i logowania przez cały czas życia aplikacji
		// i pamięta pokazywany tydzień między wejściami na zakładkę.
		services.AddSingleton<TimetableViewModel>();

		services.AddTransient<HiddenRulesPage>();
		// Singleton: nasłuchuje zmiany języka (opisy reguł).
		services.AddSingleton<HiddenRulesViewModel>();

		services.AddTransient<ActivityFormPage>();
		// Singleton: ten sam formularz ustawia ekran planu (Start…) i pokazuje strona formularza.
		services.AddSingleton<ActivityFormViewModel>();

		services.AddTransient<CalendarExportPage>();
		// Przejściowy: link subskrypcji nie zostaje w pamięci po wyjściu z ekranu.
		services.AddTransient<CalendarExportViewModel>();

		services.AddTransient<ModifiedActivitiesPage>();
		// Przejściowy: opisy w języku z chwili wejścia na ekran, lista wczytywana przy każdym wejściu.
		services.AddTransient<ModifiedActivitiesViewModel>();
	}
}
