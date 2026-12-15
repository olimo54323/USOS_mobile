using System.Text.Json;
using System.Text.Json.Serialization;

namespace UsosMobile.Api.Data;

/// <summary>
/// Lista nazw z USOS (np. <c>actions</c> dokumentu) w każdej z postaci, w jakiej może przyjść: lista napisów
/// (<c>["GET_UPO"]</c>), obiekt z flagami (<c>{"GET_UPO": true}</c> – bierzemy klucze, których wartość nie jest
/// <c>false</c> ani <c>null</c>) albo napis z separatorem <c>|</c>. Apiref nie pokazuje przykładu, więc przyjmujemy
/// wszystkie trzy; puste nazwy są pomijane.
/// </summary>
internal sealed class UsosNameListConverter : JsonConverter<List<string>?>
{
    /// <inheritdoc />
    public override List<string>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;

            case JsonTokenType.String:
                return [.. (reader.GetString() ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

            case JsonTokenType.StartArray:
                var items = new List<string>();
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    if (reader.TokenType == JsonTokenType.String && reader.GetString() is { Length: > 0 } name)
                    {
                        items.Add(name);
                    }
                    else
                    {
                        // Element innego typu (np. obiekt) pomijamy w całości.
                        reader.Skip();
                    }
                }

                return items;

            case JsonTokenType.StartObject:
                var keys = new List<string>();
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    var key = reader.GetString();
                    reader.Read();
                    var enabled = reader.TokenType is not (JsonTokenType.False or JsonTokenType.Null);
                    reader.Skip();
                    if (enabled && !string.IsNullOrWhiteSpace(key))
                    {
                        keys.Add(key);
                    }
                }

                return keys;

            default:
                throw new JsonException($"Oczekiwano listy nazw, a jest {reader.TokenType}.");
        }
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, List<string>? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartArray();
        foreach (var name in value)
        {
            writer.WriteStringValue(name);
        }

        writer.WriteEndArray();
    }
}
