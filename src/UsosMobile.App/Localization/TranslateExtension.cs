using Microsoft.Maui.Controls.Xaml;
using UsosMobile.Presentation.Localization;

namespace UsosMobile.App.Localization;

// Rozszerzenie XAML: Text="{loc:Translate Nav_Timetable}" – tekst w bieżącym języku, odświeżany po zmianie języka.
[ContentProperty(nameof(Key))]
public sealed class TranslateExtension : IMarkupExtension<BindingBase>
{
	// Rozszerzenia XAML tworzy parser, nie DI – stąd jeden statyczny dostęp do serwisu, ustawiany w MauiProgram.
	// Wyjątek ograniczony do lokalizacji; reszta kodu dostaje ILocalizationService przez konstruktor.
	public static ILocalizationService? Localization { get; set; }

	public string Key { get; set; } = string.Empty;

	public BindingBase ProvideValue(IServiceProvider serviceProvider)
	{
		var localization = Localization
			?? throw new InvalidOperationException("TranslateExtension.Localization nie zostało ustawione w MauiProgram.");

		return LocalizedBinding.Create(localization, Key);
	}

	object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);
}
