using UsosMobile.Core.Auth;

namespace UsosMobile.Core.Usos;

/// <summary>
/// Przedmioty zalogowanej osoby do wyboru w formularzu zajęć własnych: pobierane z USOS raz na sesję i trzymane
/// w pamięci (lista zmienia się tylko przy zapisach na przedmioty).
/// </summary>
/// <remarks>Nieudane pobranie nie jest zapamiętywane – następne wywołanie spróbuje ponownie.</remarks>
public sealed class UserCoursesService
{
    private readonly IUsosDataSource _usos;
    private readonly AuthService _auth;
    private readonly object _lock = new();
    private Task<IReadOnlyList<UserCourse>>? _pending;
    private UsosSession? _pendingSession;

    /// <summary>Tworzy usługę.</summary>
    /// <param name="usos">Dane z USOS.</param>
    /// <param name="auth">Sesja.</param>
    public UserCoursesService(IUsosDataSource usos, AuthService auth)
    {
        ArgumentNullException.ThrowIfNull(usos);
        ArgumentNullException.ThrowIfNull(auth);

        _usos = usos;
        _auth = auth;
    }

    /// <summary>Przedmioty zalogowanej osoby; bez sesji – pusta lista. Błąd sieci idzie do wywołującego.</summary>
    /// <param name="cancellationToken">Anulowanie.</param>
    public async Task<IReadOnlyList<UserCourse>> GetAsync(CancellationToken cancellationToken = default)
    {
        if (_auth.Session is not { } session)
        {
            return [];
        }

        Task<IReadOnlyList<UserCourse>> pending;
        lock (_lock)
        {
            if (_pending is null || _pending.IsFaulted || _pending.IsCanceled || !session.Equals(_pendingSession))
            {
                _pendingSession = session;
                _pending = _usos.GetUserCoursesAsync(CancellationToken.None);
            }

            pending = _pending;
        }

        return await pending.WaitAsync(cancellationToken).ConfigureAwait(false);
    }
}
