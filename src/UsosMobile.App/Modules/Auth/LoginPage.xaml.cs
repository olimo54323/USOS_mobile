using UsosMobile.Presentation.Auth;

namespace UsosMobile.App.Modules.Auth;

public partial class LoginPage : ContentPage
{
	public LoginPage(LoginViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = viewModel;
	}
}
