using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.Navigation;

namespace UsosMobile.Presentation.More;

/// <summary>
/// Zakładka „Więcej”: lista pozycji, które moduły zadeklarowały z miejscem <see cref="NavigationPlacement.More"/>.
/// </summary>
/// <remarks>Singleton – z tego samego powodu co <c>SettingsViewModel</c> (subskrypcja zmiany języka).</remarks>
public sealed class MoreViewModel
{
    private readonly ILocalizationService _localization;
    private readonly INavigationService _navigation;

    /// <summary>Tworzy listę z pozycji katalogu modułów.</summary>
    public MoreViewModel(ModuleCatalog catalog, ILocalizationService localization, INavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(navigation);

        _localization = localization;
        _navigation = navigation;

        Items = catalog.MoreEntries
            .Select(entry => new MoreItem(entry.Route, entry.TitleKey, localization[entry.TitleKey]))
            .ToList();

        OpenCommand = new AsyncRelayCommand<MoreItem>(OpenAsync);

        _localization.PropertyChanged += OnLanguageChanged;
    }

    /// <summary>Pozycje w kolejności z katalogu modułów.</summary>
    public IReadOnlyList<MoreItem> Items { get; }

    /// <summary>Otwiera ekran pozycji.</summary>
    public IAsyncRelayCommand<MoreItem> OpenCommand { get; }

    private Task OpenAsync(MoreItem? item) =>
        item is null ? Task.CompletedTask : _navigation.GoToAsync(item.Route);

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        foreach (var item in Items)
        {
            item.Title = _localization[item.TitleKey];
        }
    }
}

/// <summary>Pozycja listy „Więcej”.</summary>
public sealed class MoreItem : ObservableObject
{
    private string _title;

    /// <summary>Tworzy pozycję.</summary>
    public MoreItem(string route, string titleKey, string title)
    {
        Route = route;
        TitleKey = titleKey;
        _title = title;
    }

    /// <summary>Trasa ekranu.</summary>
    public string Route { get; }

    /// <summary>Klucz nazwy w <c>Strings.resx</c>.</summary>
    public string TitleKey { get; }

    /// <summary>Nazwa w bieżącym języku.</summary>
    public string Title
    {
        get => _title;
        internal set => SetProperty(ref _title, value);
    }
}
