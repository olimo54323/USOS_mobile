namespace UsosMobile.Core.Auth;

/// <summary>Powód zmiany stanu logowania.</summary>
public enum AuthStateChangeReason
{
    /// <summary>Użytkownik zalogował się.</summary>
    SignedIn,

    /// <summary>Użytkownik wylogował się sam.</summary>
    SignedOut,

    /// <summary>USOS odrzucił token (401) – sesja wygasła lub dostęp cofnięto; trzeba zalogować się ponownie.</summary>
    Expired,
}

/// <summary>Dane zdarzenia <see cref="AuthService.StateChanged"/>.</summary>
/// <param name="reason">Powód zmiany.</param>
/// <param name="session">Sesja po zmianie; <see langword="null"/> po wylogowaniu lub wygaśnięciu.</param>
public sealed class AuthStateChangedEventArgs(AuthStateChangeReason reason, UsosSession? session) : EventArgs
{
    /// <summary>Powód zmiany.</summary>
    public AuthStateChangeReason Reason { get; } = reason;

    /// <summary>Sesja po zmianie; <see langword="null"/>, gdy użytkownik nie jest już zalogowany.</summary>
    public UsosSession? Session { get; } = session;
}
