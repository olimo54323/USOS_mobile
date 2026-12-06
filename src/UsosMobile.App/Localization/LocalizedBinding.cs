using System.Diagnostics.CodeAnalysis;
using UsosMobile.Presentation.Localization;

namespace UsosMobile.App.Localization;

// Binding do tekstu w bieżącym języku: ścieżka "[Klucz]" na indeksatorze ILocalizationService.
// Po zmianie języka serwis zgłasza PropertyChanged, a MAUI pobiera tekst na nowo.
public static class LocalizedBinding
{
	// Binding ze ścieżką tekstową używa refleksji; przy przycinaniu kodu (trimming w Release) MAUI może to
	// zgłaszać ostrzeżeniem. Indeksator ILocalizationService jest używany wprost w kodzie, więc trimmer go nie usunie.
	[UnconditionalSuppressMessage("Trimming", "IL2026",
		Justification = "Indeksator ILocalizationService jest zachowany, bo jest wywoływany bezpośrednio w kodzie.")]
	public static Binding Create(ILocalizationService localization, string key) =>
		new($"[{key}]", BindingMode.OneWay, source: localization);
}
