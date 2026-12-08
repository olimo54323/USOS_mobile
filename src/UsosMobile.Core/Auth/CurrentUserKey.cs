using UsosMobile.Core.Abstractions;
using UsosMobile.Core.Settings;
using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Auth;

/// <summary>
/// Klucz właściciela danych lokalnych (np. reguł ukrycia): <c>uczelnia/identyfikator użytkownika</c>.
/// </summary>
/// <remarks>
/// <para>Sesja zna tylko uczelnię, więc identyfikator pochodzi z <c>users/user</c> – pobierany raz po zalogowaniu
/// i zapamiętany w ustawieniach do wylogowania. Dzięki temu po restarcie aplikacji klucz jest dostępny bez sieci.</para>
/// <para>Wylogowanie i wygaśnięcie sesji zapominają klucz (następna osoba może być kimś innym), ale nie dane
/// zapisane pod nim. Dlatego obiekt musi powstać przy starcie aplikacji (śledzi wylogowanie od początku).</para>
/// </remarks>
public sealed class CurrentUserKey
{
    private readonly AuthService _auth;
    private readonly IUsosDataSource _usos;
    private readonly ISettingsStore _settings;
    private readonly object _lock = new();
    private Task<string>? _pending;
    private UsosSession? _pendingSession;

    /// <summary>Tworzy klucz i zaczyna śledzić logowanie.</summary>
    /// <param name="auth">Sesja.</param>
    /// <param name="usos">Dane z USOS (profil).</param>
    /// <param name="settings">Magazyn ustawień (zapamiętany klucz).</param>
    public CurrentUserKey(AuthService auth, IUsosDataSource usos, ISettingsStore settings)
    {
        ArgumentNullException.ThrowIfNull(auth);
        ArgumentNullException.ThrowIfNull(usos);
        ArgumentNullException.ThrowIfNull(settings);

        _auth = auth;
        _usos = usos;
        _settings = settings;

        // Singleton na cały czas życia aplikacji – subskrypcji nie zwalniamy.
        _auth.StateChanged += OnAuthStateChanged;
    }

    /// <summary>
    /// Klucz zalogowanego użytkownika albo <see langword="null"/> bez sesji. Bez zapamiętanego klucza pobiera
    /// profil z USOS (błąd sieci idzie do wywołującego).
    /// </summary>
    /// <param name="cancellationToken">Anulowanie.</param>
    public async Task<string?> GetAsync(CancellationToken cancellationToken = default)
    {
        if (_auth.Session is not { } session)
        {
            return null;
        }

        var stored = _settings.GetString(SettingsKeys.UserKey);
        if (!string.IsNullOrEmpty(stored) && stored.StartsWith(session.UniversityId + "/", StringComparison.Ordinal))
        {
            return stored;
        }

        Task<string> pending;
        lock (_lock)
        {
            // Jedno pobranie profilu na sesję, nawet gdy kilka ekranów pyta naraz.
            if (_pending is null || _pending.IsFaulted || _pending.IsCanceled || !session.Equals(_pendingSession))
            {
                _pendingSession = session;
                _pending = FetchAsync(session);
            }

            pending = _pending;
        }

        return await pending.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<string> FetchAsync(UsosSession session)
    {
        var profile = await _usos.GetCurrentUserAsync(CancellationToken.None).ConfigureAwait(false);
        var key = $"{session.UniversityId}/{profile.Id}";

        // Zapis tylko, jeśli w międzyczasie nikt się nie wylogował ani nie zalogował inaczej.
        if (session.Equals(_auth.Session))
        {
            _settings.SetString(SettingsKeys.UserKey, key);
        }

        return key;
    }

    private void OnAuthStateChanged(object? sender, AuthStateChangedEventArgs e)
    {
        if (e.Reason is AuthStateChangeReason.SignedOut or AuthStateChangeReason.Expired)
        {
            lock (_lock)
            {
                _pending = null;
                _pendingSession = null;
            }

            _settings.SetString(SettingsKeys.UserKey, "");
        }
    }
}
