using System.Text.Json.Serialization;
using UsosMobile.Core.Places;
using UsosMobile.Core.Timetable;

namespace UsosMobile.Storage.Timetable;

/// <summary>
/// Zapis zajęć własnych, zmian terminów i katalogu sal w kolumnach <c>payload</c>: kontekst System.Text.Json
/// generowany przy kompilacji, wyliczenia jako nazwy (jak <see cref="TimetableJsonContext"/>).
/// </summary>
[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(CustomActivity))]
[JsonSerializable(typeof(ActivityOverride))]
[JsonSerializable(typeof(PlacesCatalog))]
internal sealed partial class CustomTimetableJsonContext : JsonSerializerContext
{
}
