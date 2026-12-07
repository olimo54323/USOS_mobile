using Android.App;
using Android.Content;
using Android.Content.PM;
using UsosMobile.Presentation.Auth;

namespace UsosMobile.App;

// Odbiera powrót z logowania USOS (io.github.olimo54323.usosmobile://auth?oauth_token=…&oauth_verifier=…)
// i przekazuje go do WebAuthenticator. Wzór z dokumentacji MAUI (Web Authenticator, Android).
// Exported: adres otwiera przeglądarka, czyli inna aplikacja. NoHistory: aktywność znika od razu po przekazaniu.
[Activity(NoHistory = true, LaunchMode = LaunchMode.SingleTop, Exported = true)]
[IntentFilter(
	new[] { Intent.ActionView },
	Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
	DataScheme = AuthCallback.Scheme,
	DataHost = AuthCallback.Host)]
public class WebAuthenticationCallbackActivity : Microsoft.Maui.Authentication.WebAuthenticatorCallbackActivity
{
}
