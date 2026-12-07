namespace UsosMobile.Presentation.Auth;

/// <summary>
/// Oczekiwanie na powrót z logowania w przeglądarce: adres powrotu (<see cref="AuthCallback.Url"/>) odbiera
/// aktywność Androida i przekazuje go do <see cref="Complete"/>, zanim aplikacja wróci na ekran.
/// </summary>
/// <remarks>
/// <para>Zamiast MAUI <c>WebAuthenticator</c>, który na części telefonów czekał bez końca i nie otwierał karty.</para>
/// <para>Parametry z adresu powrotu (token i verifier) są tylko w pamięci, do końca logowania – nic nie jest
/// zapisywane ani logowane. Adres bez trwającego logowania albo z obcym schematem lub hostem jest ignorowany
/// (aktywność powrotu musi być dostępna dla przeglądarki, więc może ją wywołać każda aplikacja); zgodność
/// <c>oauth_token</c> z rozpoczętym logowaniem sprawdza <c>AuthService</c>.</para>
/// <para>Singleton; metody wołane z wątku UI, blokada na wypadek innego wątku.</para>
/// </remarks>
public sealed class BrowserAuthSession
{
    private readonly Lock _lock = new();
    private TaskCompletionSource<IReadOnlyDictionary<string, string>?>? _pending;
    private Uri? _callbackUrl;

    /// <summary>Czy trwa oczekiwanie na powrót z przeglądarki.</summary>
    public bool IsWaiting
    {
        get
        {
            lock (_lock)
            {
                return _pending is not null;
            }
        }
    }

    /// <summary>
    /// Zaczyna oczekiwanie na powrót przez <paramref name="callbackUrl"/>. Poprzednie oczekiwanie (jeśli było)
    /// kończy się jak zamknięta przeglądarka.
    /// </summary>
    /// <param name="callbackUrl">Adres powrotu (porównywane są schemat i host).</param>
    /// <param name="cancellationToken">Anulowanie – zadanie kończy się <see cref="OperationCanceledException"/>.</param>
    /// <returns>Parametry z adresu powrotu albo <see langword="null"/>, gdy użytkownik wrócił do aplikacji bez nich.</returns>
    public Task<IReadOnlyDictionary<string, string>?> Begin(Uri callbackUrl, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(callbackUrl);

        // Kontynuacje poza blokadą i poza wywołaniem Complete (aktywność Androida kończy się od razu).
        var pending = new TaskCompletionSource<IReadOnlyDictionary<string, string>?>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        TaskCompletionSource<IReadOnlyDictionary<string, string>?>? previous;
        lock (_lock)
        {
            previous = _pending;
            _pending = pending;
            _callbackUrl = callbackUrl;
        }

        previous?.TrySetResult(null);

        if (cancellationToken.CanBeCanceled)
        {
            cancellationToken.Register(() =>
            {
                Release(pending);
                pending.TrySetCanceled(cancellationToken);
            });
        }

        return pending.Task;
    }

    /// <summary>
    /// Adres powrotu odebrany przez aplikację. Kończy oczekiwanie parametrami z adresu; ich komplet sprawdza
    /// <see cref="SignInCoordinator"/>.
    /// </summary>
    /// <param name="url">Adres, którym przeglądarka otworzyła aplikację.</param>
    /// <returns><see langword="true"/>, gdy adres zakończył trwające logowanie.</returns>
    public bool Complete(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);

        TaskCompletionSource<IReadOnlyDictionary<string, string>?>? pending;
        lock (_lock)
        {
            if (_pending is null || _callbackUrl is null || !Matches(url, _callbackUrl))
            {
                return false;
            }

            pending = _pending;
            _pending = null;
            _callbackUrl = null;
        }

        return pending.TrySetResult(ParseQuery(url));
    }

    /// <summary>
    /// Aplikacja wróciła na ekran. Bez wcześniejszego <see cref="Complete"/> znaczy to, że użytkownik zamknął
    /// kartę przeglądarki – oczekiwanie kończy się wynikiem <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// Przy udanym logowaniu adres powrotu dociera wcześniej: aktywność powrotu działa, zanim główne okno
    /// wróci na ekran, więc tu nie ma już czego kończyć.
    /// </remarks>
    public void AppResumed() => Cancel();

    /// <summary>Przerywa oczekiwanie (np. nie udało się otworzyć przeglądarki) – wynik <see langword="null"/>.</summary>
    public void Cancel()
    {
        TaskCompletionSource<IReadOnlyDictionary<string, string>?>? pending;
        lock (_lock)
        {
            pending = _pending;
            _pending = null;
            _callbackUrl = null;
        }

        pending?.TrySetResult(null);
    }

    private void Release(TaskCompletionSource<IReadOnlyDictionary<string, string>?> pending)
    {
        lock (_lock)
        {
            if (ReferenceEquals(_pending, pending))
            {
                _pending = null;
                _callbackUrl = null;
            }
        }
    }

    private static bool Matches(Uri url, Uri expected) =>
        url.IsAbsoluteUri
        && string.Equals(url.Scheme, expected.Scheme, StringComparison.OrdinalIgnoreCase)
        && string.Equals(url.Host, expected.Host, StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, string> ParseQuery(Uri url)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            var name = separator < 0 ? pair : pair[..separator];
            var value = separator < 0 ? "" : pair[(separator + 1)..];
            values[Decode(name)] = Decode(value);
        }

        return values;
    }

    private static string Decode(string value) => Uri.UnescapeDataString(value.Replace('+', ' '));
}
