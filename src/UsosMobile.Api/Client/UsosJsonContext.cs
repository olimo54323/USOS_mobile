using System.Text.Json.Serialization;
using UsosMobile.Api.Data;

namespace UsosMobile.Api.Client;

/// <summary>Treść odpowiedzi błędu USOS: <c>{"message": "...", "error": "..."}</c>.</summary>
/// <param name="Message">Opis błędu dla człowieka.</param>
/// <param name="Error">Kod błędu (nie zawsze obecny).</param>
internal sealed record UsosErrorResponse(string? Message, string? Error);

/// <summary>
/// Kontekst System.Text.Json generowany przy kompilacji: odczyt JSON działa po przycinaniu kodu w Release.
/// Nazwy pól USOS (<c>first_name</c>) trafiają do właściwości C# (<c>FirstName</c>).
/// </summary>
/// <remarks>Każdy nowy rekord odpowiedzi USOS dopisz tu atrybutem <see cref="JsonSerializableAttribute"/>.</remarks>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(UsosErrorResponse))]
[JsonSerializable(typeof(UserDto))]
[JsonSerializable(typeof(List<TermDto>))]
[JsonSerializable(typeof(List<ActivityDto>))]
[JsonSerializable(typeof(UserCoursesDto))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(Dictionary<string, FacultyDto>))]
[JsonSerializable(typeof(List<BuildingDto>))]
[JsonSerializable(typeof(Dictionary<string, BuildingRoomsDto>))]
[JsonSerializable(typeof(TimetableShareDto))]
[JsonSerializable(typeof(List<AdmDocumentDto>))]
[JsonSerializable(typeof(AdmDocumentDto))]
[JsonSerializable(typeof(ReceiveCodeDto))]
[JsonSerializable(typeof(ReceiveDto))]
internal sealed partial class UsosJsonContext : JsonSerializerContext
{
}
