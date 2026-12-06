using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using UsosMobile.Core.Abstractions;
using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.Navigation;
using UsosMobile.Presentation.Theming;

namespace UsosMobile.Integration.Tests.Fakes;

// Fałszywe zamienniki usług MAUI (Preferences, motyw, .resx, Shell): zapamiętują wywołania.
// Kopia wzorca z Presentation.Tests – tamte klasy są internal (decyzja E1.10: kopia zamiast wspólnego projektu).

// Magazyn współdzielony między „uruchomieniami” – jak Preferences, które przeżywają restart aplikacji.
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

    public string this[string key] => $"{CurrentLanguageCode}:{key}";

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

    public Task GoToAsync(string route)
    {
        Routes.Add(route);
        return Task.CompletedTask;
    }
}

// Moduł testowy z podanymi pozycjami nawigacji; niczego nie rejestruje.
internal sealed class FakeModule(string id, params NavigationEntry[] entries) : IFeatureModule
{
    public string Id { get; } = id;

    public IReadOnlyList<NavigationEntry> NavigationEntries { get; } = entries;

    public void RegisterServices(IServiceCollection services)
    {
    }

    public static NavigationEntry Tab(string route) =>
        new(route, "Key_" + route, typeof(object), NavigationPlacement.Tab, 0);

    public static NavigationEntry MoreEntry(string route, int order) =>
        new(route, "Key_" + route, typeof(object), NavigationPlacement.More, order);
}
