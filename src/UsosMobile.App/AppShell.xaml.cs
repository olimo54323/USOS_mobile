using Microsoft.Extensions.DependencyInjection;
using UsosMobile.App.Localization;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Modularity;

namespace UsosMobile.App;

public partial class AppShell : Shell
{
	public AppShell(ModuleCatalog catalog, ILocalizationService localization, IServiceProvider services)
	{
		InitializeComponent();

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

			// Binding zamiast jednorazowego tekstu: nazwa zakładki zmienia się razem z językiem.
			content.SetBinding(BaseShellItem.TitleProperty, LocalizedBinding.Create(localization, entry.TitleKey));

			// Ikonę Shell na Androidzie koloruje sam (kolor zakładki aktywnej/nieaktywnej).
			if (entry.Icon is not null)
			{
				content.Icon = ImageSource.FromFile(entry.Icon);
			}

			tabBar.Items.Add(content);
		}

		Items.Add(tabBar);

		// Pozycje „Więcej” nie są zakładkami: rejestrujemy ich trasy, żeby GoToAsync("settings") otwierało
		// ekran na stosie bieżącej zakładki. Stronę tworzy wtedy Shell przez DI.
		foreach (var entry in catalog.MoreEntries)
		{
			Routing.RegisterRoute(entry.Route, entry.PageType);
		}
	}
}
