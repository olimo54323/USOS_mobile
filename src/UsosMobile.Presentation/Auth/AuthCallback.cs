namespace UsosMobile.Presentation.Auth;

/// <summary>
/// Adres powrotu z logowania USOS do aplikacji: <c>io.github.olimo54323.usosmobile://auth</c>.
/// </summary>
/// <remarks>
/// Schemat w stylu odwróconej domeny (RFC 8252) – mała szansa, że inna aplikacja zarejestruje ten sam.
/// Stałe są używane też w atrybucie aktywności Androida, która odbiera powrót (<c>WebAuthenticationCallbackActivity</c>).
/// </remarks>
public static class AuthCallback
{
    /// <summary>Schemat adresu powrotu.</summary>
    public const string Scheme = "io.github.olimo54323.usosmobile";

    /// <summary>Host adresu powrotu.</summary>
    public const string Host = "auth";

    /// <summary>Pełny adres powrotu.</summary>
    public static Uri Url { get; } = new($"{Scheme}://{Host}");
}
