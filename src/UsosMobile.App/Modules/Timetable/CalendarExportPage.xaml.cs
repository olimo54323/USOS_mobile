using UsosMobile.Presentation.Timetable;

namespace UsosMobile.App.Modules.Timetable;

public partial class CalendarExportPage : ContentPage
{
	private readonly CalendarExportViewModel _viewModel;

	public CalendarExportPage(CalendarExportViewModel viewModel)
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
