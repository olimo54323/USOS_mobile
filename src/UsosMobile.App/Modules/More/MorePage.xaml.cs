using UsosMobile.Presentation.More;

namespace UsosMobile.App.Modules.More;

public partial class MorePage : ContentPage
{
	public MorePage(MoreViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = viewModel;
	}
}
