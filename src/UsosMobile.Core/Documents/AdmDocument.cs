using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Documents;

/// <summary>Dokument administracyjny użytkownika z USOS (<c>services/adm_documents</c>).</summary>
/// <param name="Id">Identyfikator dokumentu.</param>
/// <param name="Name">Nazwa dokumentu.</param>
/// <param name="Type">Typ dokumentu (litera z USOS).</param>
/// <param name="Actions">Czynności dostępne teraz – z nich wynika, czy dokument czeka na odbiór.</param>
public sealed record AdmDocument(string Id, LocalizedText Name, AdmDocumentType Type, AdmDocumentActions Actions)
{
    /// <summary>Nazwa typu dokumentu z USOS (do wyświetlenia).</summary>
    public LocalizedText? TypeName { get; init; }

    /// <summary>Status dokumentu z USOS – tylko do wyświetlenia, stan wynika z <see cref="Actions"/>.</summary>
    public LocalizedText? Status { get; init; }

    /// <summary>
    /// Data udostępnienia dokumentu (czas lokalny, <c>Europe/Warsaw</c>); <c>null</c>, gdy brak albo format
    /// nieznany (format pola w USOS niezweryfikowany).
    /// </summary>
    public DateTime? PublishedAt { get; init; }

    /// <summary>Data doręczenia (odbioru) dokumentu; <c>null</c>, gdy jeszcze nie odebrany albo format nieznany.</summary>
    public DateTime? DeliveredAt { get; init; }

    /// <summary>Identyfikator pliku dokumentu w <c>blobbox</c>; <c>null</c>, gdy dokument nie ma pliku.</summary>
    public string? BlobId { get; init; }

    /// <summary>Czy USOS pozwala teraz na daną czynność.</summary>
    /// <param name="action">Czynność.</param>
    public bool Allows(AdmDocumentActions action) => action != AdmDocumentActions.None && Actions.HasFlag(action);
}
