using UsosMobile.Presentation.Timetable;

namespace UsosMobile.App.Modules.Timetable;

public partial class HiddenRulesPage : ContentPage
{
	private readonly HiddenRulesViewModel _viewModel;

	public HiddenRulesPage(HiddenRulesViewModel viewModel)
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
