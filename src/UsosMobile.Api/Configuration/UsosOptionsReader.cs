using System.Text.Json;

namespace UsosMobile.Api.Configuration;

/// <summary>
/// Czyta <see cref="UsosOptions"/> z pliku <c>appsettings.secrets.json</c> (sekcja <c>Usos</c>)
/// i sprawdza wartości.
/// </summary>
/// <remarks>
/// <para>
/// Odczyt nigdy nie rzuca wyjątku z powodu zawartości pliku: każdy problem trafia do
/// <see cref="UsosConfiguration.Errors"/>. Błędy są zbierane wszystkie naraz, żeby jedna
/// poprawka pliku wystarczyła. Komunikaty nie zawierają wartości z pliku (mogą być sekretami).
/// </para>
/// <para>
/// Jeden błąd w dowolnej uczelni unieważnia całą konfigurację: to plik dewelopera, a cicho
/// pominięta uczelnia byłaby trudniejsza do zauważenia niż ostrzeżenie w logu.
/// </para>
/// </remarks>
public static class UsosOptionsReader
{
    /// <summary>Nazwa sekcji w pliku JSON.</summary>
    public const string SectionName = "Usos";

    /// <summary>Komunikat dla braku pliku.</summary>
    public const string MissingFileError =
        "Brak pliku appsettings.secrets.json – skopiuj appsettings.secrets.example.json i wpisz klucz konsumenta.";

    private const string UniversitiesName = "Universities";
    private const string DefaultUniversityName = "DefaultUniversity";

    private static readonly JsonDocumentOptions ParseOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Czyta konfigurację ze strumienia JSON. Strumienia nie zamyka.</summary>
    /// <param name="json">Zawartość pliku albo <c>null</c>, gdy pliku nie ma.</param>
    public static UsosConfiguration Read(Stream? json)
    {
        if (json is null)
        {
            return UsosConfiguration.Invalid([MissingFileError]);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, ParseOptions);
        }
        catch (JsonException e)
        {
            // Tylko numer wiersza: komunikat wyjątku mógłby zawierać fragment pliku.
            return UsosConfiguration.Invalid([$"Plik nie jest poprawnym JSON-em (wiersz {(e.LineNumber ?? 0) + 1})."]);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty(SectionName, out var section)
                || section.ValueKind != JsonValueKind.Object)
            {
                return UsosConfiguration.Invalid([$"Brak sekcji \"{SectionName}\"."]);
            }

            return ReadSection(section);
        }
    }

    private static UsosConfiguration ReadSection(JsonElement section)
    {
        if (!section.TryGetProperty(UniversitiesName, out var list)
            || list.ValueKind != JsonValueKind.Array
            || list.GetArrayLength() == 0)
        {
            return UsosConfiguration.Invalid([$"{SectionName}:{UniversitiesName}: wymagana niepusta lista uczelni."]);
        }

        var errors = new List<string>();
        var universities = new List<UsosUniversity>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var index = 0;
        foreach (var item in list.EnumerateArray())
        {
            var university = ReadUniversity(item, $"{SectionName}:{UniversitiesName}[{index}]", seenIds, errors);
            if (university is not null)
            {
                universities.Add(university);
            }

            index++;
        }

        var defaultUniversity = ReadDefaultUniversity(section, universities, seenIds, errors);

        return errors.Count == 0
            ? UsosConfiguration.Valid(new UsosOptions(universities, defaultUniversity!))
            : UsosConfiguration.Invalid(errors);
    }

    // Uczelnia albo null, gdy któreś pole jest błędne (wtedy błędy są już w liście).
    private static UsosUniversity? ReadUniversity(
        JsonElement item, string path, HashSet<string> seenIds, List<string> errors)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"{path}: wymagany obiekt uczelni.");
            return null;
        }

        var errorCount = errors.Count;

        var id = ReadRequiredText(item, path, nameof(UsosUniversity.Id), errors);
        // Id identyfikuje zapamiętany wybór użytkownika, więc nie może się powtarzać.
        if (id is not null && !seenIds.Add(id))
        {
            errors.Add($"{path}:{nameof(UsosUniversity.Id)}: identyfikator powtarza się.");
        }

        var name = ReadRequiredText(item, path, nameof(UsosUniversity.Name), errors);
        var baseUrl = ReadBaseUrl(item, path, errors);
        var consumerKey = ReadRequiredText(item, path, nameof(UsosUniversity.ConsumerKey), errors);
        var consumerSecret = ReadRequiredText(item, path, nameof(UsosUniversity.ConsumerSecret), errors);

        return errors.Count == errorCount
            ? new UsosUniversity(id!, name!, baseUrl!, consumerKey!, consumerSecret!)
            : null;
    }

    // Brak wpisu oznacza pierwszą uczelnię z listy.
    private static UsosUniversity? ReadDefaultUniversity(
        JsonElement section, List<UsosUniversity> universities, HashSet<string> seenIds, List<string> errors)
    {
        if (!section.TryGetProperty(DefaultUniversityName, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return universities.FirstOrDefault();
        }

        var id = ReadRequiredText(section, SectionName, DefaultUniversityName, errors);
        if (id is null)
        {
            return null;
        }

        // seenIds zawiera też Id uczelni z błędami – wtedy zgłaszamy tylko błąd tej uczelni.
        if (!seenIds.Contains(id))
        {
            errors.Add($"{SectionName}:{DefaultUniversityName}: brak uczelni o takim Id na liście.");
            return null;
        }

        return universities.FirstOrDefault(u => string.Equals(u.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    private static Uri? ReadBaseUrl(JsonElement item, string path, List<string> errors)
    {
        const string name = nameof(UsosUniversity.BaseUrl);

        var text = ReadRequiredText(item, path, name, errors);
        if (text is null)
        {
            return null;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var url))
        {
            errors.Add($"{path}:{name}: wymagany adres bezwzględny, np. https://usosapi.polsl.pl/.");
            return null;
        }

        // Klucz i podpisane żądania idą do tego adresu, więc tylko szyfrowane połączenie.
        if (url.Scheme != Uri.UriSchemeHttps)
        {
            errors.Add($"{path}:{name}: wymagany adres https.");
            return null;
        }

        // Ścieżki metod (np. "services/users/user") będą doklejane do adresu; bez końcowego "/"
        // Uri zastąpiłby ostatni segment adresu zamiast go przedłużyć.
        if (!url.AbsolutePath.EndsWith('/'))
        {
            errors.Add($"{path}:{name}: adres musi kończyć się znakiem \"/\".");
            return null;
        }

        return url;
    }

    // Pusty tekst lub same spacje traktujemy jak brak wartości; spacje na brzegach są usuwane
    // (łatwo je wkleić razem z kluczem).
    private static string? ReadRequiredText(JsonElement obj, string path, string name, List<string> errors)
    {
        if (!obj.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            errors.Add($"{path}:{name}: brak wartości.");
            return null;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            errors.Add($"{path}:{name}: wymagany tekst.");
            return null;
        }

        var text = element.GetString()!.Trim();
        if (text.Length == 0)
        {
            errors.Add($"{path}:{name}: brak wartości.");
            return null;
        }

        return text;
    }
}
