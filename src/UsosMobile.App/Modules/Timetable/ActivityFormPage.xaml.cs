using UsosMobile.Presentation.Timetable;

namespace UsosMobile.App.Modules.Timetable;

// Formularz ustawia ekran planu (Start…) przed przejściem; strona przy wejściu tylko dociąga przedmioty i sale.
public partial class ActivityFormPage : ContentPage
{
	private readonly ActivityFormViewModel _viewModel;

	public ActivityFormPage(ActivityFormViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = _viewModel = viewModel;
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		_viewModel.LoadCommand.Execute(null);
	}
}
