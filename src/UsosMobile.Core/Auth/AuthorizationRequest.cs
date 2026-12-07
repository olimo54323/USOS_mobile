namespace UsosMobile.Core.Auth;

/// <summary>
/// Rozpoczęte logowanie: tymczasowy request token i adres strony USOS, na której użytkownik zatwierdza dostęp.
/// </summary>
/// <param name="UniversityId">Identyfikator uczelni, na którą trwa logowanie.</param>
/// <param name="RequestToken">Tymczasowy token (ważny kilka minut, tylko do wymiany na access token).</param>
/// <param name="RequestTokenSecret">Sekret tymczasowego tokenu – potrzebny do podpisu wymiany.</param>
/// <param name="AuthorizeUrl">Adres strony zgody USOS do otwarcia w przeglądarce.</param>
public sealed record AuthorizationRequest(
    string UniversityId,
    string RequestToken,
    string RequestTokenSecret,
    Uri AuthorizeUrl)
{
    /// <summary>Opis bez tokenu i sekretu, bezpieczny do logów.</summary>
    public override string ToString() =>
        $"AuthorizationRequest {{ UniversityId = {UniversityId}, RequestToken = ***, RequestTokenSecret = *** }}";
}
