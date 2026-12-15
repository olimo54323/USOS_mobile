namespace UsosMobile.Api.Client;

/// <summary>Surowa odpowiedź metody USOS, która nie zwraca JSON (plik, XML).</summary>
/// <param name="Content">Treść odpowiedzi.</param>
/// <param name="MediaType">Typ MIME z nagłówka <c>Content-Type</c>; <c>null</c>, gdy go nie ma.</param>
/// <param name="FileName">Nazwa pliku z nagłówka <c>Content-Disposition</c>; <c>null</c>, gdy jej nie ma.</param>
public sealed record UsosRawResponse(byte[] Content, string? MediaType, string? FileName);
