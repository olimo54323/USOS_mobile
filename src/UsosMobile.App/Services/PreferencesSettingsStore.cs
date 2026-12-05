using Microsoft.Maui.Storage;
using UsosMobile.Core.Abstractions;

namespace UsosMobile.App.Services;

// Magazyn ustawień na MAUI Preferences (na Androidzie: SharedPreferences aplikacji).
// Tylko przekazuje tekst – parsowanie i wartości domyślne są w Core (SettingsService).
public sealed class PreferencesSettingsStore : ISettingsStore
{
	private readonly IPreferences _preferences;

	public PreferencesSettingsStore(IPreferences preferences)
	{
		ArgumentNullException.ThrowIfNull(preferences);
		_preferences = preferences;
	}

	public string? GetString(string key) => _preferences.Get<string?>(key, null);

	public void SetString(string key, string value) => _preferences.Set(key, value);
}
