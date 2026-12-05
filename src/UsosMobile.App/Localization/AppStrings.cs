using System.Globalization;
using System.Resources;

namespace UsosMobile.App.Localization;

// Dostęp do tekstów z Resources/Strings/Strings.resx.
// Tymczasowo statyczny: w E1.6 zastąpi go lokalizator z przełączaniem języka w locie.
public static class AppStrings
{
	// Nazwa zasobu = RootNamespace + ścieżka katalogów + nazwa pliku (bez .resx).
	private static readonly ResourceManager StringsResource =
		new("UsosMobile.App.Resources.Strings.Strings", typeof(AppStrings).Assembly);

	// Brakujący klucz zwraca sam klucz – widać go od razu na ekranie, zamiast pustego miejsca.
	public static string Get(string key) =>
		StringsResource.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
