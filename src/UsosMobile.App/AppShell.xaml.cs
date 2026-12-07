using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.ApplicationModel;
using UsosMobile.App.Localization;
using UsosMobile.Presentation.Auth;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Modularity;

namespace UsosMobile.App;

public partial class AppShell : Shell
{
	private readonly AuthGate _gate;
	private readonly List<(NavigationEntry Entry, Tab Tab)> _tabs = [];

	public AppShell(ModuleCatalog catalog, ILocalizationService localization, IServiceProvider services, AuthGate gate)
	{
		InitializeComponent();
		_gate = gate;

		// Dolny pasek powstaje z pozycji modułów – powłoka nie zna żadnego modułu z nazwy.
		var tabBar = new TabBar();

		foreach (var entry in catalog.Tabs)
		{
			var content = new ShellContent
			{
				Route = entry.Route,
				// DataTemplate: strona powstaje dopiero przy pierwszym wejściu w zakładkę, a tworzy ją DI,
				// więc może dostać w konstruktorze swoje zależności (np. ViewModel).
				ContentTemplate = new DataTemplate(() =>
				{
					var page = (Page)services.GetRequiredService(entry.PageType);
					page.SetBinding(Page.TitleProperty, LocalizedBinding.Create(localization, entry.TitleKey));
					return page;
				}),
			};

			// Jawny Tab (pozycja paska) zamiast niejawnego opakowania ShellContent: na Androidzie wyłącza się
			// pozycję paska (Tab.IsEnabled), a nie samą treść.
			var tab = new Tab();
			tab.Items.Add(content);

			// Binding zamiast jednorazowego tekstu: nazwa zakładki zmienia się razem z językiem.
			tab.SetBinding(BaseShellItem.TitleProperty, LocalizedBinding.Create(localization, entry.TitleKey));
			content.SetBinding(BaseShellItem.TitleProperty, LocalizedBinding.Create(localization, entry.TitleKey));

			// Ikonę Shell na Androidzie koloruje sam (kolor zakładki aktywnej/nieaktywnej).
			if (entry.Icon is not null)
			{
				tab.Icon = ImageSource.FromFile(entry.Icon);
			}

			tabBar.Items.Add(tab);
			_tabs.Add((entry, tab));
		}

		Items.Add(tabBar);

		// Pozycje „Więcej” i ekrany bez pozycji (np. logowanie) nie są zakładkami: rejestrujemy ich trasy,
		// żeby GoToAsync("settings") otwierało ekran na stosie bieżącej zakładki. Stronę tworzy wtedy Shell przez DI.
		foreach (var entry in catalog.MoreEntries.Concat(catalog.RouteOnlyEntries))
		{
			Routing.RegisterRoute(entry.Route, entry.PageType);
		}

		// Zakładki wymagające logowania są nieaktywne, dopóki AuthGate nie wczyta sesji.
		ApplyTabAccess();
		_gate.Changed += (_, _) => MainThread.BeginInvokeOnMainThread(ApplyTabAccess);
		Loaded += OnLoaded;
	}

	// Sesję wczytujemy dopiero po załadowaniu powłoki: bez sesji AuthGate nawiguje do ekranu logowania,
	// a to wymaga gotowego Shell.Current. Kolejne Loaded (np. po odtworzeniu okna) AuthGate pomija.
	private async void OnLoaded(object? sender, EventArgs e) => await _gate.InitializeAsync();

	private void ApplyTabAccess()
	{
		foreach (var (entry, tab) in _tabs)
		{
			tab.IsEnabled = _gate.IsTabEnabled(entry);
		}
	}
}
