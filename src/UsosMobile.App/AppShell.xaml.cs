using Microsoft.Extensions.DependencyInjection;
using UsosMobile.App.Localization;
using UsosMobile.Presentation.Modularity;

namespace UsosMobile.App;

public partial class AppShell : Shell
{
	public AppShell(ModuleCatalog catalog, IServiceProvider services)
	{
		InitializeComponent();

		// Dolny pasek powstaje z pozycji modułów – powłoka nie zna żadnego modułu z nazwy.
		var tabBar = new TabBar();

		foreach (var entry in catalog.Tabs)
		{
			var title = AppStrings.Get(entry.TitleKey);

			var content = new ShellContent
			{
				Title = title,
				Route = entry.Route,
				// DataTemplate: strona powstaje dopiero przy pierwszym wejściu w zakładkę, a tworzy ją DI,
				// więc może dostać w konstruktorze swoje zależności (np. ViewModel).
				ContentTemplate = new DataTemplate(() =>
				{
					var page = (Page)services.GetRequiredService(entry.PageType);
					page.Title = title;
					return page;
				}),
			};

			// Ikonę Shell na Androidzie koloruje sam (kolor zakładki aktywnej/nieaktywnej).
			if (entry.Icon is not null)
			{
				content.Icon = ImageSource.FromFile(entry.Icon);
			}

			tabBar.Items.Add(content);
		}

		Items.Add(tabBar);
	}
}
