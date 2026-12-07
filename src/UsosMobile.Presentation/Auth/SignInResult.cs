using UsosMobile.Core.Auth;

namespace UsosMobile.Presentation.Auth;

/// <summary>Wynik próby logowania.</summary>
public enum SignInStatus
{
    /// <summary>Zalogowano; sesja zapisana.</summary>
    Success,

    /// <summary>Użytkownik zamknął przeglądarkę – bez komunikatu o błędzie.</summary>
    Cancelled,

    /// <summary>Logowanie nie powiodło się (sieć, USOS, niepoprawny powrót lub PIN).</summary>
    Failed,
}

/// <summary>Wynik logowania z sesją (sukces) albo przyczyną błędu.</summary>
/// <param name="Status">Wynik.</param>
/// <param name="Session">Sesja po zalogowaniu.</param>
/// <param name="Error">Przyczyna niepowodzenia.</param>
public sealed record SignInResult(SignInStatus Status, UsosSession? Session = null, Exception? Error = null)
{
    /// <summary>Zalogowano.</summary>
    /// <param name="session">Zapisana sesja.</param>
    public static SignInResult Succeeded(UsosSession session) => new(SignInStatus.Success, session);

    /// <summary>Użytkownik przerwał logowanie.</summary>
    public static SignInResult Cancelled() => new(SignInStatus.Cancelled);

    /// <summary>Logowanie nie powiodło się.</summary>
    /// <param name="error">Przyczyna.</param>
    public static SignInResult Failed(Exception error) => new(SignInStatus.Failed, Error: error);
}
