namespace UsosMobile.Api.OAuth;

/// <summary>
/// Dane do podpisu OAuth 1.0a: klucz konsumenta (aplikacja) i opcjonalnie token (użytkownik).
/// </summary>
/// <param name="ConsumerKey">Klucz konsumenta z panelu deweloperskiego USOS.</param>
/// <param name="ConsumerSecret">Sekret konsumenta.</param>
/// <param name="Token">
/// Token: tymczasowy (request token) przy wymianie na access token, stały (access token) przy zwykłych
/// zapytaniach; <c>null</c> przy zapytaniach podpisanych samym kluczem konsumenta (np. <c>request_token</c>).
/// </param>
/// <param name="TokenSecret">Sekret tokenu; <c>null</c>, gdy nie ma tokenu.</param>
public sealed record OAuthCredentials(
    string ConsumerKey,
    string ConsumerSecret,
    string? Token = null,
    string? TokenSecret = null)
{
    /// <summary>Opis bez sekretów, bezpieczny do logów.</summary>
    public override string ToString() =>
        $"OAuthCredentials {{ ConsumerKey = ***, ConsumerSecret = ***, Token = {(Token is null ? "brak" : "***")}, TokenSecret = *** }}";
}
