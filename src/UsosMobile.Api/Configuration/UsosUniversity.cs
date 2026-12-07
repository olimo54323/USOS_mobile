namespace UsosMobile.Api.Configuration;

/// <summary>
/// Uczelnia z listy logowania: adres jej instancji USOS API i klucz konsumenta (OAuth 1.0a)
/// zarejestrowany dla tej aplikacji na tej uczelni.
/// </summary>
/// <param name="Id">Stały identyfikator, np. <c>polsl</c> (zapamiętywany jako wybór użytkownika).</param>
/// <param name="Name">Nazwa wyświetlana na liście, np. „Politechnika Śląska w Gliwicach”.</param>
/// <param name="BaseUrl">Adres instancji, np. <c>https://usosapi.polsl.pl/</c> (https, zakończony <c>/</c>).</param>
/// <param name="ConsumerKey">Klucz konsumenta z panelu deweloperskiego USOS uczelni.</param>
/// <param name="ConsumerSecret">Sekret konsumenta z panelu deweloperskiego USOS uczelni.</param>
public sealed record UsosUniversity(string Id, string Name, Uri BaseUrl, string ConsumerKey, string ConsumerSecret)
{
    /// <summary>Opis bez klucza i sekretu, bezpieczny do logów.</summary>
    /// <remarks>
    /// Domyślny <c>ToString()</c> rekordu wypisuje wszystkie pola, więc sekret trafiłby do logu
    /// przy każdym <c>LogInformation("{University}", university)</c>.
    /// </remarks>
    public override string ToString() =>
        $"UsosUniversity {{ Id = {Id}, BaseUrl = {BaseUrl}, ConsumerKey = ***, ConsumerSecret = *** }}";
}
