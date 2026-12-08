using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UsosMobile.Api.Data;

/// <summary>
/// Identyfikator z USOS jako tekst, bez względu na to, czy przyszedł jako liczba (<c>123</c>), czy jako
/// napis (<c>"123"</c>). Apiref nie określa tego dla pól planu zajęć, więc przyjmujemy obie postaci.
/// </summary>
internal sealed class UsosIdConverter : JsonConverter<string?>
{
    /// <inheritdoc />
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        ReadId(ref reader);

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStringValue(value);
        }
    }

    /// <summary>Odczyt jednego identyfikatora z bieżącego tokenu.</summary>
    /// <exception cref="JsonException">Token nie jest liczbą, napisem ani <c>null</c>.</exception>
    internal static string? ReadId(ref Utf8JsonReader reader) => reader.TokenType switch
    {
        JsonTokenType.String => reader.GetString(),
        // Liczba zostaje w postaci z JSON (bez zaokrągleń i zmiany zapisu).
        JsonTokenType.Number => Encoding.UTF8.GetString(
            reader.HasValueSequence ? reader.ValueSequence.ToArray() : reader.ValueSpan),
        JsonTokenType.Null => null,
        _ => throw new JsonException($"Oczekiwano identyfikatora (liczby lub napisu), a jest {reader.TokenType}."),
    };
}

/// <summary>Lista identyfikatorów z USOS (np. <c>lecturer_ids</c>) jako teksty; puste elementy są pomijane.</summary>
internal sealed class UsosIdListConverter : JsonConverter<List<string>?>
{
    /// <inheritdoc />
    public override List<string>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException($"Oczekiwano listy identyfikatorów, a jest {reader.TokenType}.");
        }

        var ids = new List<string>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (UsosIdConverter.ReadId(ref reader) is { Length: > 0 } id)
            {
                ids.Add(id);
            }
        }

        return ids;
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
        foreach (var id in value)
        {
            writer.WriteStringValue(id);
        }

        writer.WriteEndArray();
    }
}
