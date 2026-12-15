namespace UsosMobile.Core.Documents;

/// <summary>
/// Typ dokumentu administracyjnego z pola <c>type</c>. Apiref podaje tylko litery; ich znaczenie jest
/// niezweryfikowane, dlatego do wyświetlania służy <see cref="AdmDocument.TypeName"/> z USOS.
/// </summary>
public enum AdmDocumentType
{
    /// <summary>Typ spoza listy z apiref albo brak typu.</summary>
    Unknown = 0,

    /// <summary>Typ <c>D</c>.</summary>
    D,

    /// <summary>Typ <c>P</c>.</summary>
    P,

    /// <summary>Typ <c>W</c>.</summary>
    W,

    /// <summary>Typ <c>Z</c>.</summary>
    Z,
}
