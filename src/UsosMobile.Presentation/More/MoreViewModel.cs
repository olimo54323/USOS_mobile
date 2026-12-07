using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsosMobile.Core.Auth;
using UsosMobile.Presentation.Auth;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.Navigation;

namespace UsosMobile.Presentation.More;

/// <summary>
/// Zakładka „Więcej” w trzech blokach: konto (u góry), pozycje modułów z miejscem
/// <see cref="NavigationPlacement.More"/> (środek) i logowanie/wylogowanie (dół).
/// </summary>
/// <remarks>
/// Bez sesji pozycje z <see cref="NavigationEntry.RequiresSignIn"/> są nieaktywne, a blok konta pokazuje
/// „Niezalogowany”. Singleton – z tego samego powodu co <c>SettingsViewModel</c> (subskrypcje języka i logowania).
/// </remarks>
public sealed class MoreViewModel : ObservableObject
{
    private readonly ILocalizationService _localization;
    private readonly INavigationService _navigation;
    private readonly AuthService _auth;
    private readonly IUniversityDirectory _universities;

    /// <summary>Tworzy listę z pozycji katalogu modułów i stan konta.</summary>
    public MoreViewModel(
        ModuleCatalog catalog,
        ILocalizationService localization,
        INavigationService navigation,
        AuthService auth,
        IUniversityDirectory universities)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(navigation);
        ArgumentNullException.ThrowIfNull(auth);
        ArgumentNullException.ThrowIfNull(universities);

        _localization = localization;
        _navigation = navigation;
        _auth = auth;
        _universities = universities;

        Items = catalog.MoreEntries
            .Select(entry => new MoreItem(entry.Route, entry.TitleKey, localization[entry.TitleKey], entry.RequiresSignIn))
            .ToList();

        OpenCommand = new AsyncRelayCommand<MoreItem>(OpenAsync);
        SignInCommand = new AsyncRelayCommand(() => _navigation.GoToAsync(AuthRoutes.Login));
        SignOutCommand = new AsyncRelayCommand(SignOutAsync);

        RefreshAccess();

        _localization.PropertyChanged += OnLanguageChanged;
        _auth.StateChanged += OnAuthStateChanged;
    }

    /// <summary>Pozycje w kolejności z katalogu modułów.</summary>
    public IReadOnlyList<MoreItem> Items { get; }

    /// <summary>Czy użytkownik jest zalogowany (który przycisk w dolnym bloku jest widoczny).</summary>
    public bool IsSignedIn => _auth.IsSignedIn;

    /// <summary>Odwrotność <see cref="IsSignedIn"/> – widoczność przycisku „Zaloguj się” bez konwertera w XAML.</summary>
    public bool IsGuest => !_auth.IsSignedIn;

    /// <summary>Tekst bloku konta: nazwa uczelni po zalogowaniu, „Niezalogowany” bez sesji.</summary>
    public string AccountTitle =>
        _auth.Session is { } session
            ? _universities.Universities.FirstOrDefault(u => string.Equals(u.Id, session.UniversityId, StringComparison.OrdinalIgnoreCase))?.Name
              ?? session.UniversityId
            : _localization["More_Guest"];

    /// <summary>Otwiera ekran pozycji (tylko aktywnej).</summary>
    public IAsyncRelayCommand<MoreItem> OpenCommand { get; }

    /// <summary>Otwiera ekran logowania.</summary>
    public IAsyncRelayCommand SignInCommand { get; }

    /// <summary>Wylogowuje po potwierdzeniu.</summary>
    public IAsyncRelayCommand SignOutCommand { get; }

    private Task OpenAsync(MoreItem? item) =>
        item is null || !item.IsEnabled ? Task.CompletedTask : _navigation.GoToAsync(item.Route);

    private async Task SignOutAsync()
    {
        var confirmed = await _navigation.ConfirmAsync(
            _localization["More_SignOutTitle"],
            _localization["More_SignOutQuestion"],
            _localization["Common_Yes"],
            _localization["Common_No"]);

        if (confirmed)
        {
            await _auth.SignOutAsync();
        }
    }

    private void RefreshAccess()
    {
        foreach (var item in Items)
        {
            item.IsEnabled = !item.RequiresSignIn || _auth.IsSignedIn;
        }

        OnPropertyChanged(nameof(IsSignedIn));
        OnPropertyChanged(nameof(IsGuest));
        OnPropertyChanged(nameof(AccountTitle));
    }

    private void OnAuthStateChanged(object? sender, AuthStateChangedEventArgs e) => RefreshAccess();

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        foreach (var item in Items)
        {
            item.Title = _localization[item.TitleKey];
        }

        OnPropertyChanged(nameof(AccountTitle));
    }
}

/// <summary>Pozycja listy „Więcej”.</summary>
public sealed class MoreItem : ObservableObject
{
    private string _title;
    private bool _isEnabled = true;

    /// <summary>Tworzy pozycję.</summary>
    public MoreItem(string route, string titleKey, string title, bool requiresSignIn = false)
    {
        Route = route;
        TitleKey = titleKey;
        _title = title;
        RequiresSignIn = requiresSignIn;
    }

    /// <summary>Trasa ekranu.</summary>
    public string Route { get; }

    /// <summary>Klucz nazwy w <c>Strings.resx</c>.</summary>
    public string TitleKey { get; }

    /// <summary>Czy pozycja wymaga zalogowania.</summary>
    public bool RequiresSignIn { get; }

    /// <summary>Nazwa w bieżącym języku.</summary>
    public string Title
    {
        get => _title;
        internal set => SetProperty(ref _title, value);
    }

    /// <summary>Czy pozycję można otworzyć (bez sesji – tylko te, które nie wymagają logowania).</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        internal set => SetProperty(ref _isEnabled, value);
    }
}
