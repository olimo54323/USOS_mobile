namespace UsosMobile.Api.Client;

/// <summary>Rodzaj błędu zapytania do USOS API – decyduje, jak aplikacja ma zareagować.</summary>
public enum UsosErrorKind
{
    /// <summary>HTTP 401: token wygasł, został cofnięty albo podpis jest błędny – trzeba zalogować się ponownie.</summary>
    Unauthorized,

    /// <summary>HTTP 403: brak dostępu do metody lub danych.</summary>
    Forbidden,

    /// <summary>HTTP 400 i inne 4xx: błędne parametry albo brak wymaganego uprawnienia (scope).</summary>
    BadRequest,

    /// <summary>HTTP 429: przekroczony limit zapytań – spróbować później.</summary>
    RateLimited,

    /// <summary>HTTP 5xx: błąd lub niedostępność serwera USOS.</summary>
    Server,

    /// <summary>Brak połączenia, błąd sieci albo przekroczony czas odpowiedzi.</summary>
    Network,

    /// <summary>Odpowiedź, której nie da się odczytać (np. niepoprawny JSON).</summary>
    InvalidResponse,
}
