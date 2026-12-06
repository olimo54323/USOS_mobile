using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Theming;

namespace UsosMobile.App.Theming;

// Stosuje motyw w MAUI: buduje słownik zasobów z kolorów presetu i podmienia go w zasobach aplikacji.
// Widoki odwołują się do kolorów przez {DynamicResource <rola>}, więc podmiana słownika
// przemalowuje cały interfejs od razu, bez restartu.
public sealed class MauiThemeService : IThemeService
{
	private ThemeMode _mode = ThemeMode.System;
	private string? _presetId;
	private ResourceDictionary? _current;
	private Application? _subscribedApp;

	public void Apply(ThemeMode mode, string? presetId)
	{
		var app = Application.Current ?? throw new InvalidOperationException("Brak Application.Current.");

		_mode = mode;
		_presetId = presetId;

		// UserAppTheme steruje kontrolkami natywnymi (np. klawiatura, okna dialogowe) i paskiem statusu.
		app.UserAppTheme = mode switch
		{
			ThemeMode.Light => AppTheme.Light,
			ThemeMode.Dark => AppTheme.Dark,
			_ => AppTheme.Unspecified,
		};

		// Przy trybie „Systemowy” trzeba zareagować, gdy użytkownik przełączy ciemny motyw w telefonie.
		if (_subscribedApp is null)
		{
			app.RequestedThemeChanged += OnRequestedThemeChanged;
			_subscribedApp = app;
		}

		ApplyColors(app);
	}

	private void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e)
	{
		if (_subscribedApp is not null)
		{
			ApplyColors(_subscribedApp);
		}
	}

	private void ApplyColors(Application app)
	{
		var scheme = ThemeResolver.Resolve(_mode, _presetId, app.PlatformAppTheme == AppTheme.Dark);

		var colors = new ResourceDictionary();
		foreach (var (role, color) in scheme.Colors)
		{
			colors[role.ToString()] = Color.FromRgb(color.R, color.G, color.B);
		}

		// Kolory pochodne (nie ma ich w presecie): stan wyłączony według Material 3 = OnSurface z przezroczystością.
		var onSurface = scheme[ColorRole.OnSurface];
		var onSurfaceColor = Color.FromRgb(onSurface.R, onSurface.G, onSurface.B);
		colors["OnSurfaceDisabled"] = onSurfaceColor.WithAlpha(0.38f);
		colors["DisabledContainer"] = onSurfaceColor.WithAlpha(0.12f);

		var merged = app.Resources.MergedDictionaries;
		if (_current is not null)
		{
			merged.Remove(_current);
		}

		merged.Add(colors);
		_current = colors;
	}
}
