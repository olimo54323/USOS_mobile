using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Auth;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Theming;

namespace UsosMobile.App;

public partial class App : Application
{
	private readonly AppShell _shell;
	private readonly SettingsService _settings;
	private readonly IThemeService _theme;
	private readonly ILocalizationService _localization;
	private readonly BrowserAuthSession _browserAuth;

	// App tworzy DI (UseMauiApp<App>), więc powłokę i usługi dostajemy w konstruktorze.
	public App(
		AppShell shell,
		SettingsService settings,
		IThemeService theme,
		ILocalizationService localization,
		BrowserAuthSession browserAuth)
	{
		InitializeComponent();
		_shell = shell;
		_settings = settings;
		_theme = theme;
		_localization = localization;
		_browserAuth = browserAuth;
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		// Język i motyw z zapisanych ustawień przed pokazaniem okna – bez mignięcia wartości domyślnych.
		// Tutaj, a nie w konstruktorze, bo Application.Current jest już na pewno ustawione.
		var settings = _settings.Load();
		_localization.SetLanguage(settings.Language);
		_theme.Apply(settings.Theme, settings.ColorPresetId);

		var window = new Window(_shell);

		// Powrót na ekran bez adresu powrotu z logowania = użytkownik zamknął kartę przeglądarki.
		// Przy udanym logowaniu adres dociera wcześniej (WebAuthenticationCallbackActivity), więc to nic nie zmienia.
		window.Resumed += (_, _) => _browserAuth.AppResumed();

		return window;
	}
}
