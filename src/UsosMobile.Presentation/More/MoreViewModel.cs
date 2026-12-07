using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Usos;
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
/// <para>Bez sesji pozycje z <see cref="NavigationEntry.RequiresSignIn"/> są nieaktywne, a blok konta pokazuje
/// „Niezalogowany”. Singleton – z tego samego powodu co <c>SettingsViewModel</c> (subskrypcje języka i logowania).</para>
/// <para>Imię, nazwisko i numer albumu pobiera <see cref="LoadProfileCommand"/> raz na sesję. Do czasu pobrania
/// (albo gdy się nie uda, np. bez sieci) blok konta pokazuje samą nazwę uczelni.</para>
/// </remarks>
public sealed class MoreViewModel : ObservableObject
{
    private readonly ILocalizationService _localization;
    private readonly INavigationService _navigation;
    private readonly AuthService _auth;
    private readonly IUniversityDirectory _universities;
    private readonly IUsosDataSource _data;

    // Profil należy do sesji, dla której go pobrano; _requestedFor chroni przed drugim pobraniem w trakcie pierwszego.
    private UserProfile? _profile;
    private UsosSession? _profileSession;
    private UsosSession? _requestedFor;

    /// <summary>Tworzy listę z pozycji katalogu modułów i stan konta.</summary>
    public MoreViewModel(
        ModuleCatalog catalog,
        ILocalizationService localization,
        INavigationService navigation,
        AuthService auth,
        IUniversityDirectory universities,
        IUsosDataSource data)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(navigation);
        ArgumentNullException.ThrowIfNull(auth);
        ArgumentNullException.ThrowIfNull(universities);
        ArgumentNullException.ThrowIfNull(data);

        _localization = localization;
        _navigation = navigation;
        _auth = auth;
        _universities = universities;
        _data = data;

        Items = catalog.MoreEntries
            .Select(entry => new MoreItem(entry.Route, entry.TitleKey, localization[entry.TitleKey], entry.RequiresSignIn))
            .ToList();

        OpenCommand = new AsyncRelayCommand<MoreItem>(OpenAsync);
        SignInCommand = new AsyncRelayCommand(() => _navigation.GoToAsync(AuthRoutes.Login));
        SignOutCommand = new AsyncRelayCommand(SignOutAsync);
        LoadProfileCommand = new AsyncRelayCommand(LoadProfileAsync);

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

    /// <summary>
    /// Pierwszy wiersz bloku konta: imię i nazwisko po pobraniu profilu, wcześniej nazwa uczelni,
    /// „Niezalogowany” bez sesji.
    /// </summary>
    public string AccountTitle =>
        _auth.Session is null ? _localization["More_Guest"]
        : CurrentProfile is { } profile ? profile.FullName
        : UniversityName;

    /// <summary>
    /// Drugi wiersz bloku konta (tylko z pobranym profilem): „Nr albumu … · uczelnia” albo sama uczelnia,
    /// gdy USOS nie podał numeru albumu.
    /// </summary>
    public string AccountDetail
    {
        get
        {
            if (CurrentProfile is not { } profile)
            {
                return "";
            }

            return profile.StudentNumber is { } number
                ? string.Format(CultureInfo.CurrentCulture, _localization["More_StudentNumber"], number) + " · " + UniversityName
                : UniversityName;
        }
    }

    /// <summary>Czy drugi wiersz bloku konta jest widoczny.</summary>
    public bool HasAccountDetail => AccountDetail.Length > 0;

    /// <summary>Pobiera imię, nazwisko i numer albumu (raz na sesję; błąd zostawia samą nazwę uczelni).</summary>
    public IAsyncRelayCommand LoadProfileCommand { get; }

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

    // Profil tylko dla bieżącej sesji – po wylogowaniu lub zalogowaniu na inne konto stary nie jest pokazywany.
    private UserProfile? CurrentProfile =>
        _profile is not null && _auth.Session is { } session && session.Equals(_profileSession) ? _profile : null;

    private string UniversityName =>
        _auth.Session is { } session
            ? _universities.Universities.FirstOrDefault(u => string.Equals(u.Id, session.UniversityId, StringComparison.OrdinalIgnoreCase))?.Name
              ?? session.UniversityId
            : "";

    private async Task LoadProfileAsync()
    {
        var session = _auth.Session;
        if (session is null || session.Equals(_profileSession) || session.Equals(_requestedFor))
        {
            return;
        }

        _requestedFor = session;
        try
        {
            var profile = await _data.GetCurrentUserAsync();
            if (session.Equals(_requestedFor))
            {
                _profile = profile;
                _profileSession = session;
                RefreshAccount();
            }
        }
        catch (Exception)
        {
            // Brak sieci, błąd USOS albo wygaśnięcie sesji (to obsługuje AuthService): blok konta zostaje
            // z nazwą uczelni, a kolejne wejście na ekran spróbuje ponownie.
        }
        finally
        {
            if (session.Equals(_requestedFor))
            {
                _requestedFor = null;
            }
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
        RefreshAccount();
    }

    private void RefreshAccount()
    {
        OnPropertyChanged(nameof(AccountTitle));
        OnPropertyChanged(nameof(AccountDetail));
        OnPropertyChanged(nameof(HasAccountDetail));
    }

    private void OnAuthStateChanged(object? sender, AuthStateChangedEventArgs e)
    {
        // Każda zmiana sesji unieważnia pobrany profil i trwające pobieranie.
        _profile = null;
        _profileSession = null;
        _requestedFor = null;
        RefreshAccess();
    }

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        foreach (var item in Items)
        {
            item.Title = _localization[item.TitleKey];
        }

        RefreshAccount();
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
