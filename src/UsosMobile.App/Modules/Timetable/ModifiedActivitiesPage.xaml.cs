using UsosMobile.Presentation.Timetable;

namespace UsosMobile.App.Modules.Timetable;

public partial class ModifiedActivitiesPage : ContentPage
{
	private readonly ModifiedActivitiesViewModel _viewModel;

	public ModifiedActivitiesPage(ModifiedActivitiesViewModel viewModel)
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
