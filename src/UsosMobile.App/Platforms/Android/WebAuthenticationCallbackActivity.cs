using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Microsoft.Extensions.DependencyInjection;
using UsosMobile.Presentation.Auth;

namespace UsosMobile.App;

// Odbiera powrót z logowania USOS (io.github.olimo54323.usosmobile://auth?oauth_token=…&oauth_verifier=…)
// i przekazuje adres do BrowserAuthSession – zanim główne okno wróci na ekran, więc wynik jest gotowy,
// gdy okno zgłosi powrót. Potem zamyka kartę Chrome (ClearTop do MainActivity) i sama się kończy.
// Exported: adres otwiera przeglądarka, czyli inna aplikacja. Obcy adres BrowserAuthSession ignoruje.
// Adres nie jest nigdzie zapisywany ani logowany.
[Activity(NoHistory = true, LaunchMode = LaunchMode.SingleTop, Exported = true)]
[IntentFilter(
	new[] { Intent.ActionView },
	Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
	DataScheme = AuthCallback.Scheme,
	DataHost = AuthCallback.Host)]
public class WebAuthenticationCallbackActivity : Activity
{
	protected override void OnCreate(Bundle? savedInstanceState)
	{
		base.OnCreate(savedInstanceState);
		HandleCallback(Intent);
	}

	protected override void OnNewIntent(Intent? intent)
	{
		base.OnNewIntent(intent);
		HandleCallback(intent);
	}

	private void HandleCallback(Intent? intent)
	{
		if (intent?.Data?.ToString() is { } data
			&& Uri.TryCreate(data, UriKind.Absolute, out var url)
			&& IPlatformApplication.Current?.Services.GetService<BrowserAuthSession>() is { } session)
		{
			session.Complete(url);
		}

		// Powrót do aplikacji: zamyka kartę przeglądarki leżącą nad MainActivity.
		var main = new Intent(this, typeof(MainActivity));
		main.AddFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop);
		StartActivity(main);
		Finish();
	}
}
