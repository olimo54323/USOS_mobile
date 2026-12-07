using UsosMobile.Core.Auth;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.Navigation;

namespace UsosMobile.Presentation.Auth;

/// <summary>
/// Dostęp do zakładek zależny od logowania i przejścia między ekranem logowania a aplikacją.
/// </summary>
/// <remarks>
/// <para>Bez sesji (i zanim sesja zostanie wczytana) zakładki z <see cref="NavigationEntry.RequiresSignIn"/>
/// są nieaktywne. Ekran logowania leży na stosie pierwszej zakładki, która logowania nie wymaga („Więcej”).</para>
/// <para>Trasy wynikają z katalogu modułów – bramka nie zna żadnego modułu z nazwy.</para>
/// </remarks>
public sealed class AuthGate
{
    private readonly AuthService _auth;
    private readonly INavigationService _navigation;
    private readonly string? _guestTabRoute;
    private readonly string? _homeTabRoute;
    private bool _initializeStarted;
    private bool _loaded;

    /// <summary>Tworzy bramkę i zaczyna nasłuchiwać zmian logowania.</summary>
    /// <param name="auth">Stan logowania.</param>
    /// <param name="catalog">Katalog modułów (zakładki).</param>
    /// <param name="navigation">Nawigacja.</param>
    public AuthGate(AuthService auth, ModuleCatalog catalog, INavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(auth);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(navigation);

        _auth = auth;
        _navigation = navigation;
        _guestTabRoute = catalog.Tabs.FirstOrDefault(t => !t.RequiresSignIn)?.Route;
        _homeTabRoute = catalog.Tabs.FirstOrDefault()?.Route;

        _auth.StateChanged += OnAuthStateChanged;
    }

    /// <summary>Zgłaszane, gdy zmienia się dostępność zakładek (po wczytaniu sesji, zalogowaniu, wylogowaniu).</summary>
    public event EventHandler? Changed;

    /// <summary>Trasa ekranu logowania: na stosie zakładki dostępnej bez logowania.</summary>
    public string LoginRoute => _guestTabRoute is null ? AuthRoutes.Login : $"//{_guestTabRoute}/{AuthRoutes.Login}";

    /// <summary>Czy zakładka jest aktywna w bieżącym stanie logowania.</summary>
    /// <param name="entry">Pozycja nawigacji.</param>
    public bool IsTabEnabled(NavigationEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return !entry.RequiresSignIn || (_loaded && _auth.IsSignedIn);
    }

    /// <summary>
    /// Wczytuje sesję zapisaną przy poprzednim uruchomieniu; bez sesji przechodzi do ekranu logowania.
    /// Kolejne wywołania nic nie robią.
    /// </summary>
    public async Task InitializeAsync()
    {
        if (_initializeStarted)
        {
            return;
        }

        _initializeStarted = true;
        await _auth.InitializeAsync();
        _loaded = true;
        Changed?.Invoke(this, EventArgs.Empty);

        if (!_auth.IsSignedIn)
        {
            await NavigateAsync(LoginRoute);
        }
    }

    private async void OnAuthStateChanged(object? sender, AuthStateChangedEventArgs e)
    {
        _loaded = true;
        Changed?.Invoke(this, EventArgs.Empty);

        if (e.Reason == AuthStateChangeReason.SignedIn)
        {
            // Najpierw zdejmujemy ekran logowania ze stosu „Więcej”, potem przechodzimy do pierwszej zakładki.
            if (_guestTabRoute is not null)
            {
                await NavigateAsync($"//{_guestTabRoute}");
            }

            if (_homeTabRoute is not null)
            {
                await NavigateAsync($"//{_homeTabRoute}");
            }
        }
        else
        {
            await NavigateAsync(LoginRoute);
        }
    }

    // Błąd nawigacji (np. powłoka jeszcze niegotowa) nie może wywrócić aplikacji: stan zakładek i tak
    // jest już poprawny, a użytkownik dojdzie do logowania z bloku konta w „Więcej”.
    private async Task NavigateAsync(string route)
    {
        try
        {
            await _navigation.GoToAsync(route);
        }
        catch (Exception)
        {
        }
    }
}
