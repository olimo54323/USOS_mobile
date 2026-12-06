using UsosMobile.Presentation.Settings;

namespace UsosMobile.App.Modules.Settings;

public partial class SettingsPage : ContentPage
{
	// Stronę tworzy Shell przez DI (trasa zarejestrowana w AppShell), więc ViewModel przychodzi w konstruktorze.
	public SettingsPage(SettingsViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = viewModel;
	}
}
