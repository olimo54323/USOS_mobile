using Microsoft.Extensions.DependencyInjection;
using UsosMobile.Presentation.Auth;
using UsosMobile.Presentation.Modularity;

namespace UsosMobile.App.Modules.Auth;

// Moduł logowania: ekran „Zaloguj” (sama trasa – otwierany z bloku konta w „Więcej” i przez AuthGate).
public sealed class AuthModule : IFeatureModule
{
	public string Id => "auth";

	public IReadOnlyList<NavigationEntry> NavigationEntries { get; } =
	[
		new(AuthRoutes.Login, "Login_Title", typeof(LoginPage), NavigationPlacement.RouteOnly, Order: 0),
	];

	public void RegisterServices(IServiceCollection services)
	{
		services.AddTransient<LoginPage>();
		// Singleton: ViewModel nasłuchuje zmian logowania (komunikat „Sesja wygasła”) i języka.
		services.AddSingleton<LoginViewModel>();
	}
}
