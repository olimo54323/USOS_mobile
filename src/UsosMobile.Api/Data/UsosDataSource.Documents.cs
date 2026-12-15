using System.Globalization;
using System.Text.Json;
using UsosMobile.Api.Client;
using UsosMobile.Api.OAuth;
using UsosMobile.Core.Documents;
using UsosMobile.Core.Usos;

namespace UsosMobile.Api.Data;

/// <summary>Dokumenty administracyjne (<c>services/adm_documents</c> i <c>services/blobbox/get</c>).</summary>
public sealed partial class UsosDataSource : IUsosDocumentsSource
{
    private const string UserDocumentsMethod = "adm_documents/user_documents";
    private const string DocumentMethod = "adm_documents/document";
    private const string GenerateCodeMethod = "adm_documents/generate_code";
    private const string ReceiveMethod = "adm_documents/receive";
    private const string UpoMethod = "adm_documents/get_upo";
    private const string UpdMethod = "adm_documents/get_upd";
    private const string BlobMethod = "blobbox/get";
    private const string DocumentFields = "id|published_date|delivered_date|id_blobbox|actions|name|status|type|type_name";

    private const string PdfMediaType = "application/pdf";
    private const string XmlMediaType = "application/xml";

    // Format dat dokumentów jest niezweryfikowany: najpierw ten z tt/student, potem warianty bez sekund i bez czasu.
    private static readonly string[] DocumentDateFormats =
    [
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd HH:mm",
        "yyyy-MM-dd'T'HH:mm:ss",
        "yyyy-MM-dd",
    ];

    // Znaki niedozwolone w nazwie pliku na Androidzie i Windows (nazwa z nagłówka serwera nie jest zaufana).
    private static readonly char[] InvalidFileNameChars = ['/', '\\', ':', '*', '?', '"', '<', '>', '|', '\0'];

    /// <inheritdoc />
    public async Task<IReadOnlyList<AdmDocument>> GetUserDocumentsAsync(CancellationToken cancellationToken = default)
    {
        var documents = await CallAsync(
            UserDocumentsMethod,
            [new("fields", DocumentFields)],
            UsosJsonContext.Default.ListAdmDocumentDto,
            cancellationToken);

        // Dokument bez identyfikatora jest bezużyteczny (nie da się go otworzyć ani odebrać) – pomijamy go.
        return [.. documents.Select(ToDocument).OfType<AdmDocument>()];
    }

    /// <inheritdoc />
    public async Task<AdmDocument> GetDocumentAsync(string documentId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);

        var document = await CallAsync(
            DocumentMethod,
            [new("id", documentId), new("fields", DocumentFields)],
            UsosJsonContext.Default.AdmDocumentDto,
            cancellationToken);

        return ToDocument(document)
            ?? throw InvalidResponse(DocumentMethod, "Dokument bez identyfikatora w odpowiedzi.");
    }

    /// <inheritdoc />
    public async Task<ReceiveCodeInfo> SendReceiveCodeAsync(
        string documentId,
        string language,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);

        var response = await CallAsync(
            GenerateCodeMethod,
            [new("id", documentId), new("lang", language == "en" ? "en" : "pl")],
            UsosJsonContext.Default.ReceiveCodeDto,
            cancellationToken);

        return new ReceiveCodeInfo(Blank(response.Email), ParseDocumentDate(response.Date));
    }

    /// <inheritdoc />
    public async Task<ReceiveResult> ReceiveDocumentAsync(
        string documentId,
        string code,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        var response = await CallAsync(
            ReceiveMethod,
            [new("id", documentId), new("code", code.Trim())],
            UsosJsonContext.Default.ReceiveDto,
            cancellationToken);

        // Apiref: pusty obiekt to sukces, status „Err” to odrzucenie z komunikatem.
        if (string.IsNullOrWhiteSpace(response.Status))
        {
            return ReceiveResult.Success;
        }

        if (string.Equals(response.Status, "Err", StringComparison.OrdinalIgnoreCase))
        {
            return ReceiveResult.Failed(ToMessage(response.Message));
        }

        // Nieznany status: nie zgadujemy, czy pismo odebrano – wywołujący odświeży dokument.
        throw InvalidResponse(ReceiveMethod, $"Nieznany status odbioru: {response.Status}.");
    }

    /// <inheritdoc />
    public async Task<DocumentFile> GetDocumentFileAsync(string blobId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(blobId);

        // Apiref: blobbox/get ignoruje token – podpisujemy samym kluczem konsumenta.
        var response = await CallRawAsync(BlobMethod, [new("blob_id", blobId)], withToken: false, cancellationToken);

        // Typ pliku niezweryfikowany: bez konkretnego Content-Type zakładamy PDF.
        var mediaType = response.MediaType is null or "application/octet-stream" ? PdfMediaType : response.MediaType;
        return new DocumentFile(
            response.Content,
            mediaType,
            SafeFileName(response.FileName) ?? $"dokument_{SafeFileName(blobId)}{ExtensionFor(mediaType)}");
    }

    /// <inheritdoc />
    public Task<DocumentFile> GetUpoAsync(string documentId, CancellationToken cancellationToken = default) =>
        GetCertificateAsync(UpoMethod, "upo", documentId, cancellationToken);

    /// <inheritdoc />
    public Task<DocumentFile> GetUpdAsync(string documentId, CancellationToken cancellationToken = default) =>
        GetCertificateAsync(UpdMethod, "upd", documentId, cancellationToken);

    private async Task<DocumentFile> GetCertificateAsync(
        string method,
        string prefix,
        string documentId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);

        var response = await CallRawAsync(method, [new("adm_document_id", documentId)], withToken: true, cancellationToken);

        // UPO/UPD to zawsze XML (format CRWDE), niezależnie od nagłówka serwera.
        return new DocumentFile(
            response.Content,
            XmlMediaType,
            SafeFileName(response.FileName) ?? $"{prefix}_{SafeFileName(documentId)}.xml");
    }

    private async Task<UsosRawResponse> CallRawAsync(
        string method,
        IEnumerable<KeyValuePair<string, string>> arguments,
        bool withToken,
        CancellationToken cancellationToken)
    {
        var session = _auth.Session
            ?? throw new InvalidOperationException("Użytkownik nie jest zalogowany do USOS.");
        var university = FindUniversity(session.UniversityId);

        var credentials = withToken
            ? new OAuthCredentials(university.ConsumerKey, university.ConsumerSecret, session.AccessToken.Token, session.AccessToken.Secret)
            : new OAuthCredentials(university.ConsumerKey, university.ConsumerSecret);

        try
        {
            return await _clients.Create().CallRawAsync(university.BaseUrl, method, arguments, credentials, cancellationToken);
        }
        catch (UsosApiException ex) when (withToken && ex.Kind == UsosErrorKind.Unauthorized)
        {
            // Jak w CallAsync. Bez tokenu 401 dotyczy klucza konsumenta albo pliku, nie sesji – sesja zostaje.
            await _auth.HandleUnauthorizedAsync(session);
            throw;
        }
    }

    private static AdmDocument? ToDocument(AdmDocumentDto document)
    {
        if (Blank(document.Id) is not { } id)
        {
            return null;
        }

        return new AdmDocument(id, ToText(document.Name) ?? new LocalizedText(id, id), ToDocumentType(document.Type), ToActions(document.Actions))
        {
            TypeName = ToText(document.TypeName),
            Status = ToText(document.Status),
            PublishedAt = ParseDocumentDate(document.PublishedDate),
            DeliveredAt = ParseDocumentDate(document.DeliveredDate),
            BlobId = Blank(document.IdBlobbox),
        };
    }

    private static AdmDocumentType ToDocumentType(string? type) => type?.Trim().ToUpperInvariant() switch
    {
        "D" => AdmDocumentType.D,
        "P" => AdmDocumentType.P,
        "W" => AdmDocumentType.W,
        "Z" => AdmDocumentType.Z,
        _ => AdmDocumentType.Unknown,
    };

    // Nieznane czynności pomijamy: USOS może dodać nowe, a aplikacja ich nie obsługuje.
    private static AdmDocumentActions ToActions(List<string>? actions) =>
        (actions ?? []).Aggregate(AdmDocumentActions.None, (all, action) => all | action.Trim().ToUpperInvariant() switch
        {
            "RECEIVE_DOCUMENT" => AdmDocumentActions.ReceiveDocument,
            "GET_DOCUMENT" => AdmDocumentActions.GetDocument,
            "GET_UPO" => AdmDocumentActions.GetUpo,
            "GET_UPD" => AdmDocumentActions.GetUpd,
            _ => AdmDocumentActions.None,
        });

    // Nieczytelna data nie psuje całej listy – dokument pokażemy bez niej.
    private static DateTime? ParseDocumentDate(string? value) =>
        DateTime.TryParseExact(value?.Trim(), DocumentDateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : null;

    private static LocalizedText? ToMessage(JsonElement? message) => message switch
    {
        { ValueKind: JsonValueKind.String } text when Blank(text.GetString()) is { } value => new LocalizedText(value, value),
        { ValueKind: JsonValueKind.Object } dict => ToText(new LangDictDto(StringProperty(dict, "pl"), StringProperty(dict, "en"))),
        _ => null,
    };

    private static string? StringProperty(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? SafeFileName(string? name)
    {
        if (Blank(name) is not { } value)
        {
            return null;
        }

        // Tylko nazwa, bez katalogów z nagłówka (np. „../”), i bez znaków niedozwolonych w systemie plików.
        var fileName = value.Replace('\\', '/').Split('/').Last();
        foreach (var invalid in InvalidFileNameChars)
        {
            fileName = fileName.Replace(invalid, '_');
        }

        return Blank(fileName.Trim('.', ' '));
    }

    private static string ExtensionFor(string mediaType) => mediaType.ToLowerInvariant() switch
    {
        PdfMediaType => ".pdf",
        XmlMediaType or "text/xml" => ".xml",
        "image/jpeg" => ".jpg",
        "image/png" => ".png",
        "text/plain" => ".txt",
        _ => "",
    };
}
