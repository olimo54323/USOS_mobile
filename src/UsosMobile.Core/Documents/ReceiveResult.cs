using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Documents;

/// <summary>
/// Wynik próby odbioru dokumentu (<c>adm_documents/receive</c>). Nieudana próba (np. zły kod) nie jest wyjątkiem –
/// USOS zwraca ją w treści odpowiedzi, a komunikat (liczba pozostałych prób albo potrzeba nowego kodu) pokazujemy
/// użytkownikowi bez zmian.
/// </summary>
/// <param name="Succeeded">Czy dokument został odebrany.</param>
/// <param name="Message">Komunikat USOS przy niepowodzeniu; <c>null</c> przy sukcesie albo gdy USOS go nie podał.</param>
public sealed record ReceiveResult(bool Succeeded, LocalizedText? Message)
{
    /// <summary>Odbiór udany.</summary>
    public static ReceiveResult Success { get; } = new(true, null);

    /// <summary>Odbiór odrzucony przez USOS.</summary>
    /// <param name="message">Komunikat USOS.</param>
    public static ReceiveResult Failed(LocalizedText? message) => new(false, message);
}

/// <summary>Potwierdzenie wysłania kodu odbioru (<c>adm_documents/generate_code</c>).</summary>
/// <param name="Email">Adres, na który USOS wysłał kod; <c>null</c>, gdy go nie podał.</param>
/// <param name="SentAt">Czas wysłania według USOS; <c>null</c>, gdy brak albo format nieznany.</param>
public sealed record ReceiveCodeInfo(string? Email, DateTime? SentAt);
