using System.ComponentModel;
using UsosMobile.Core.Abstractions;
using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Navigation;
using UsosMobile.Presentation.Theming;

namespace UsosMobile.Presentation.Tests.Fakes;

// Fałszywe usługi do testów ViewModeli: zapamiętują wywołania zamiast działać na MAUI.

internal sealed class InMemorySettingsStore : ISettingsStore
{
    public Dictionary<string, string> Values { get; } = new();

    public string? GetString(string key) => Values.TryGetValue(key, out var value) ? value : null;

    public void SetString(string key, string value) => Values[key] = value;
}

internal sealed class FakeThemeService : IThemeService
{
    public List<(ThemeMode Mode, string? PresetId)> Calls { get; } = [];

    public void Apply(ThemeMode mode, string? presetId) => Calls.Add((mode, presetId));
}

// Tekst = "<kod języka>:<klucz>", np. "pl:Theme_Dark" – w testach widać, w jakim języku powstał.
internal sealed class FakeLocalizationService : ILocalizationService
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public List<AppLanguage> Calls { get; } = [];

    public string CurrentLanguageCode { get; private set; } = "pl";

    // Teksty ustawione przez test (np. z miejscami {0}); pozostałe klucze – „język:klucz”.
    public Dictionary<string, string> Texts { get; } = new();

    public string this[string key] => Texts.TryGetValue(key, out var text) ? text : $"{CurrentLanguageCode}:{key}";

    public void SetLanguage(AppLanguage language)
    {
        Calls.Add(language);
        CurrentLanguageCode = language == AppLanguage.English ? "en" : "pl";
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

internal sealed class FakeNavigationService : INavigationService
{
    public List<string> Routes { get; } = [];

    // Odpowiedź użytkownika w oknie potwierdzenia.
    public bool ConfirmAnswer { get; set; } = true;

    public List<(string Title, string Message)> Confirmations { get; } = [];

    // Błąd nawigacji (np. powłoka jeszcze niegotowa).
    public Exception? GoToError { get; set; }

    public Task GoToAsync(string route)
    {
        Routes.Add(route);
        return GoToError is null ? Task.CompletedTask : Task.FromException(GoToError);
    }

    public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel)
    {
        Confirmations.Add((title, message));
        return Task.FromResult(ConfirmAnswer);
    }
}
