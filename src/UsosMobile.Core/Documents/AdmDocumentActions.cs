namespace UsosMobile.Core.Documents;

/// <summary>
/// Czynności, które USOS pozwala wykonać na dokumencie (pole <c>actions</c> z <c>adm_documents</c>). Stan dokumentu
/// czytamy z nich, a nie z pola <c>status</c>, które jest tylko tekstem do wyświetlenia.
/// </summary>
[Flags]
public enum AdmDocumentActions
{
    /// <summary>Brak dostępnych czynności.</summary>
    None = 0,

    /// <summary>Dokument czeka na odbiór (<c>RECEIVE_DOCUMENT</c>): kod na e-mail, potem <c>receive</c>.</summary>
    ReceiveDocument = 1,

    /// <summary>Można pobrać plik dokumentu (<c>GET_DOCUMENT</c>, przez <c>blobbox/get</c>).</summary>
    GetDocument = 2,

    /// <summary>Można pobrać UPO (<c>GET_UPO</c>).</summary>
    GetUpo = 4,

    /// <summary>Można pobrać UPD (<c>GET_UPD</c>).</summary>
    GetUpd = 8,
}
