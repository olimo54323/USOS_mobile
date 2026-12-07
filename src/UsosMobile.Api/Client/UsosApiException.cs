using System.Net;

namespace UsosMobile.Api.Client;

/// <summary>
/// Nieudane zapytanie do USOS API. Komunikat zawiera metodę, rodzaj błędu, kod HTTP i opis z odpowiedzi USOS –
/// nigdy nagłówka <c>Authorization</c>, tokenu ani sekretów, więc wyjątek można bezpiecznie logować.
/// </summary>
public sealed class UsosApiException : Exception
{
    /// <summary>Tworzy wyjątek.</summary>
    /// <param name="kind">Rodzaj błędu.</param>
    /// <param name="method">Metoda USOS, np. <c>users/user</c>.</param>
    /// <param name="statusCode">Kod HTTP; <c>null</c>, gdy odpowiedź nie dotarła.</param>
    /// <param name="usosMessage">Opis błędu z pola <c>message</c> odpowiedzi USOS.</param>
    /// <param name="usosError">Kod błędu z pola <c>error</c> odpowiedzi USOS.</param>
    /// <param name="innerException">Przyczyna, np. błąd sieci.</param>
    public UsosApiException(
        UsosErrorKind kind,
        string method,
        HttpStatusCode? statusCode = null,
        string? usosMessage = null,
        string? usosError = null,
        Exception? innerException = null)
        : base(BuildMessage(kind, method, statusCode, usosMessage), innerException)
    {
        Kind = kind;
        Method = method;
        StatusCode = statusCode;
        UsosMessage = usosMessage;
        UsosError = usosError;
    }

    /// <summary>Rodzaj błędu.</summary>
    public UsosErrorKind Kind { get; }

    /// <summary>Metoda USOS, której dotyczy błąd.</summary>
    public string Method { get; }

    /// <summary>Kod HTTP; <c>null</c>, gdy odpowiedź nie dotarła.</summary>
    public HttpStatusCode? StatusCode { get; }

    /// <summary>Opis błędu od USOS (pole <c>message</c>), jeśli był.</summary>
    public string? UsosMessage { get; }

    /// <summary>Kod błędu od USOS (pole <c>error</c>), jeśli był.</summary>
    public string? UsosError { get; }

    private static string BuildMessage(UsosErrorKind kind, string method, HttpStatusCode? statusCode, string? usosMessage)
    {
        var status = statusCode is null ? "bez odpowiedzi" : $"HTTP {(int)statusCode}";
        return $"USOS API {method}: {kind} ({status}). {usosMessage ?? "Brak opisu błędu."}";
    }
}
