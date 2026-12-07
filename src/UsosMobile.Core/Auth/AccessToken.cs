namespace UsosMobile.Core.Auth;

/// <summary>
/// Access token OAuth 1.0a użytkownika: token i jego sekret, którym aplikacja podpisuje zapytania do USOS.
/// </summary>
/// <param name="Token">Token (wysyłany w nagłówku zapytań).</param>
/// <param name="Secret">Sekret tokenu (tylko do podpisu, nigdy nie jest wysyłany).</param>
public sealed record AccessToken(string Token, string Secret)
{
    /// <summary>Opis bez tokenu i sekretu, bezpieczny do logów.</summary>
    public override string ToString() => "AccessToken { Token = ***, Secret = *** }";
}
