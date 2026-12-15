namespace UsosMobile.Core.Documents;

/// <summary>
/// Dokumenty administracyjne z USOS (scope <c>adm_documents</c>; implementacja w projekcie Api). Każde wywołanie
/// idzie do USOS; cache jest warstwę wyżej.
/// </summary>
/// <remarks>
/// Odrzucony token (401) z metod podpisanych tokenem kończy sesję jak w <see cref="Usos.IUsosDataSource"/>.
/// <see cref="GetDocumentFileAsync"/> jest podpisane samym kluczem konsumenta, więc jego 401 sesji nie kończy.
/// </remarks>
public interface IUsosDocumentsSource
{
    /// <summary>Dokumenty zalogowanego użytkownika (<c>adm_documents/user_documents</c>) w kolejności z USOS.</summary>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="InvalidOperationException">Użytkownik nie jest zalogowany.</exception>
    Task<IReadOnlyList<AdmDocument>> GetUserDocumentsAsync(CancellationToken cancellationToken = default);

    /// <summary>Jeden dokument (<c>adm_documents/document</c>), np. po odbiorze.</summary>
    /// <param name="documentId">Identyfikator dokumentu.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="InvalidOperationException">Użytkownik nie jest zalogowany.</exception>
    Task<AdmDocument> GetDocumentAsync(string documentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Zleca wysłanie kodu odbioru e-mailem (<c>adm_documents/generate_code</c>). Samo wysłanie kodu niczego nie
    /// odbiera (niezweryfikowane na żywym API).
    /// </summary>
    /// <param name="documentId">Identyfikator dokumentu.</param>
    /// <param name="language">Język wiadomości: <c>pl</c> albo <c>en</c> (inne jak <c>pl</c>).</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<ReceiveCodeInfo> SendReceiveCodeAsync(string documentId, string language, CancellationToken cancellationToken = default);

    /// <summary>
    /// Odbiera dokument kodem z e-maila (<c>adm_documents/receive</c>). Udany odbiór najpewniej jest formalnym
    /// doręczeniem pisma i nie da się go cofnąć (apiref tego nie opisuje).
    /// </summary>
    /// <param name="documentId">Identyfikator dokumentu.</param>
    /// <param name="code">Kod z wiadomości e-mail.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<ReceiveResult> ReceiveDocumentAsync(string documentId, string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Plik dokumentu (<c>blobbox/get</c>, podpis samym kluczem konsumenta). Czy USOS odda go bez tokenu,
    /// zależy od uprawnień bloba – niezweryfikowane.
    /// </summary>
    /// <param name="blobId">Identyfikator pliku (<see cref="AdmDocument.BlobId"/>).</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<DocumentFile> GetDocumentFileAsync(string blobId, CancellationToken cancellationToken = default);

    /// <summary>UPO dokumentu jako XML (<c>adm_documents/get_upo</c>).</summary>
    /// <param name="documentId">Identyfikator dokumentu.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<DocumentFile> GetUpoAsync(string documentId, CancellationToken cancellationToken = default);

    /// <summary>UPD dokumentu jako XML (<c>adm_documents/get_upd</c>).</summary>
    /// <param name="documentId">Identyfikator dokumentu.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<DocumentFile> GetUpdAsync(string documentId, CancellationToken cancellationToken = default);
}
