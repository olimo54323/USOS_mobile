using UsosMobile.Presentation.More;

namespace UsosMobile.App.Modules.More;

public partial class MorePage : ContentPage
{
	private readonly MoreViewModel _viewModel;

	public MorePage(MoreViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = _viewModel = viewModel;
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();

		// Profil (imię, nazwisko, numer albumu) pobierany raz na sesję – kolejne wejścia nic nie wysyłają.
		_viewModel.LoadProfileCommand.Execute(null);
	}
}
