using System.Text.Json.Serialization;
using UsosMobile.Core.Timetable;

namespace UsosMobile.Storage.Timetable;

/// <summary>
/// Zapis zajęć w kolumnie <c>payload</c>: kontekst System.Text.Json generowany przy kompilacji (jak w Api),
/// wartości wyliczeń jako nazwy – zmiana kolejności w wyliczeniu nie psuje zapisanych danych.
/// </summary>
[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(List<TimetableActivity>))]
internal sealed partial class TimetableJsonContext : JsonSerializerContext
{
}
