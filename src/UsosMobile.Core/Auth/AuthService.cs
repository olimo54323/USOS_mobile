namespace UsosMobile.Core.Auth;

/// <summary>
/// Stan logowania aplikacji: bieżąca sesja, logowanie, wylogowanie i reakcja na odrzucony token (401).
/// </summary>
/// <remarks>
/// <para>Jedna sesja naraz. Każda zmiana stanu zapisuje lub czyści <see cref="ITokenStore"/> i zgłasza
/// <see cref="StateChanged"/> (po zakończeniu operacji, poza blokadą – obsługa zdarzenia może wywołać kolejną).</para>
/// <para>Bez <c>ConfigureAwait(false)</c>: wywołana z wątku UI usługa wraca na wątek UI, więc obsługa
/// zdarzenia może od razu zmieniać widok.</para>
/// </remarks>
public sealed class AuthService
{
    private readonly ITokenStore _store;
    private readonly IUsosAuthorizationFlow _flow;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private UsosSession? _session;

    /// <summary>Tworzy usługę.</summary>
    /// <param name="store">Magazyn sesji.</param>
    /// <param name="flow">Kroki logowania OAuth do USOS.</param>
    public AuthService(ITokenStore store, IUsosAuthorizationFlow flow)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(flow);
        _store = store;
        _flow = flow;
    }

    /// <summary>Zgłaszane po zalogowaniu, wylogowaniu i wygaśnięciu sesji.</summary>
    public event EventHandler<AuthStateChangedEventArgs>? StateChanged;

    /// <summary>Bieżąca sesja; <see langword="null"/>, gdy użytkownik nie jest zalogowany.</summary>
    public UsosSession? Session => Volatile.Read(ref _session);

    /// <summary>Czy użytkownik jest zalogowany.</summary>
    public bool IsSignedIn => Session is not null;

    /// <summary>
    /// Wczytuje sesję zapisaną przy poprzednim uruchomieniu. Nie zgłasza <see cref="StateChanged"/> –
    /// po wywołaniu odczytaj <see cref="IsSignedIn"/>.
    /// </summary>
    /// <remarks>
    /// Błąd odczytu (np. magazyn przywrócony z kopii zapasowej na innym telefonie nie da się odszyfrować)
    /// oznacza brak sesji, a magazyn jest czyszczony, żeby błąd nie wracał przy każdym starcie.
    /// </remarks>
    public async Task InitializeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            UsosSession? loaded;
            try
            {
                loaded = await _store.LoadAsync();
            }
            catch (Exception)
            {
                loaded = null;
                await TryClearStoreAsync();
            }

            Volatile.Write(ref _session, loaded);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Rozpoczyna logowanie: zwraca request token i adres strony zgody USOS.</summary>
    /// <param name="universityId">Identyfikator uczelni z konfiguracji USOS.</param>
    /// <param name="callbackUrl">Adres powrotu po zgodzie; <see langword="null"/> – tryb PIN.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    public Task<AuthorizationRequest> BeginSignInAsync(
        string universityId,
        Uri? callbackUrl,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(universityId);
        return _flow.StartAsync(universityId, callbackUrl, cancellationToken);
    }

    /// <summary>Kończy logowanie: wymienia verifier na access token, zapisuje sesję i zgłasza zmianę stanu.</summary>
    /// <param name="request">Wynik <see cref="BeginSignInAsync"/>.</param>
    /// <param name="verifier">Verifier z adresu powrotu albo PIN przepisany przez użytkownika.</param>
    /// <param name="returnedToken">
    /// <c>oauth_token</c> z adresu powrotu (jeśli był). Musi być równy request tokenowi – inaczej ktoś podsunął
    /// verifier z cudzego logowania.
    /// </param>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="InvalidOperationException">Token z adresu powrotu nie pasuje do rozpoczętego logowania.</exception>
    public async Task<UsosSession> CompleteSignInAsync(
        AuthorizationRequest request,
        string verifier,
        string? returnedToken = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(verifier);

        if (returnedToken is not null && !string.Equals(returnedToken, request.RequestToken, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Adres powrotu nie pasuje do rozpoczętego logowania.");
        }

        // PIN bywa wklejany ze spacjami lub znakiem nowej linii.
        var accessToken = await _flow.CompleteAsync(request, verifier.Trim(), cancellationToken);
        var session = new UsosSession(request.UniversityId, accessToken);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            await _store.SaveAsync(session);
            Volatile.Write(ref _session, session);
        }
        finally
        {
            _gate.Release();
        }

        OnStateChanged(AuthStateChangeReason.SignedIn, session);
        return session;
    }

    /// <summary>Wylogowuje: usuwa token i sekret z magazynu i zgłasza zmianę stanu (także bez aktywnej sesji).</summary>
    public async Task SignOutAsync()
    {
        await _gate.WaitAsync();
        try
        {
            await _store.ClearAsync();
            Volatile.Write(ref _session, null);
        }
        finally
        {
            _gate.Release();
        }

        OnStateChanged(AuthStateChangeReason.SignedOut, null);
    }

    /// <summary>
    /// Reakcja na odpowiedź 401: usuwa sesję, którą podpisano odrzucone zapytanie, i zgłasza wygaśnięcie.
    /// </summary>
    /// <param name="failedSession">Sesja użyta w odrzuconym zapytaniu.</param>
    /// <returns><see langword="true"/>, gdy sesja została usunięta.</returns>
    /// <remarks>
    /// Nic nie robi, gdy bieżąca sesja jest inna (np. 401 ze starego zapytania dotarło po ponownym zalogowaniu)
    /// albo gdy kilka zapytań dostało 401 naraz i sesję już usunięto – zdarzenie zgłaszane jest raz.
    /// </remarks>
    public async Task<bool> HandleUnauthorizedAsync(UsosSession failedSession)
    {
        ArgumentNullException.ThrowIfNull(failedSession);

        await _gate.WaitAsync();
        try
        {
            if (_session is null || !_session.Equals(failedSession))
            {
                return false;
            }

            await _store.ClearAsync();
            Volatile.Write(ref _session, null);
        }
        finally
        {
            _gate.Release();
        }

        OnStateChanged(AuthStateChangeReason.Expired, null);
        return true;
    }

    private async Task TryClearStoreAsync()
    {
        try
        {
            await _store.ClearAsync();
        }
        catch (Exception)
        {
            // Magazyn i tak jest nieczytelny; aplikacja działa dalej bez sesji, a zapis po zalogowaniu go nadpisze.
        }
    }

    private void OnStateChanged(AuthStateChangeReason reason, UsosSession? session) =>
        StateChanged?.Invoke(this, new AuthStateChangedEventArgs(reason, session));
}
