namespace UsosMobile.Core.Auth;

/// <summary>
/// Sesja zalogowanego użytkownika: uczelnia i access token. Aplikacja ma najwyżej jedną sesję naraz –
/// zmiana uczelni oznacza wylogowanie i ponowne logowanie.
/// </summary>
/// <param name="UniversityId">Identyfikator uczelni z konfiguracji USOS, np. <c>polsl</c>.</param>
/// <param name="AccessToken">Access token użytkownika na tej uczelni.</param>
public sealed record UsosSession(string UniversityId, AccessToken AccessToken)
{
    /// <summary>Opis z uczelnią, bez tokenu i sekretu.</summary>
    public override string ToString() => $"UsosSession {{ UniversityId = {UniversityId}, AccessToken = *** }}";
}
