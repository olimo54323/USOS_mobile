using UsosMobile.App.Modules.Auth;
using UsosMobile.App.Modules.Grades;
using UsosMobile.App.Modules.More;
using UsosMobile.App.Modules.Rooms;
using UsosMobile.App.Modules.Settings;
using UsosMobile.App.Modules.Timetable;
using UsosMobile.Presentation.Modularity;

namespace UsosMobile.App.Modules;

// Jedyne miejsce z listą modułów aplikacji. Nowy moduł = jedna linia tutaj.
public static class AppModules
{
	public static IReadOnlyList<IFeatureModule> Create() =>
	[
		new TimetableModule(),
		new GradesModule(),
		new RoomsModule(),
		new MoreModule(),
		new SettingsModule(),
		new AuthModule(),
	];
}
