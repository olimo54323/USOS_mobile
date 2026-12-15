namespace UsosMobile.Core.Documents;

/// <summary>Plik pobrany z USOS: treść dokumentu (<c>blobbox/get</c>) albo XML UPO/UPD.</summary>
/// <param name="Content">Treść pliku.</param>
/// <param name="MediaType">Typ MIME, np. <c>application/pdf</c>.</param>
/// <param name="FileName">Proponowana nazwa pliku, bez katalogów.</param>
public sealed record DocumentFile(byte[] Content, string MediaType, string FileName);
