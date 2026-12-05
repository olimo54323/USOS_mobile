namespace UsosMobile.App;

public partial class App : Application
{
	private readonly AppShell _shell;

	// App tworzy DI (UseMauiApp<App>), więc powłokę z jej zależnościami dostajemy w konstruktorze.
	public App(AppShell shell)
	{
		InitializeComponent();
		_shell = shell;
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(_shell);
	}
}
