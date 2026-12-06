using System.Text;
using UsosMobile.Api.Configuration;

namespace UsosMobile.Api.Tests.Configuration;

public class UsosOptionsReaderTests
{
    private const string Key = "klucz-testowy";
    private const string Secret = "sekret-testowy";
    private const string First = "Usos:Universities[0]";
    private const string Second = "Usos:Universities[1]";

    private static UsosConfiguration Read(string json) =>
        UsosOptionsReader.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    private static string University(
        string id = "polsl",
        string name = "Politechnika Śląska",
        string baseUrl = "https://usosapi.polsl.pl/",
        string key = Key,
        string secret = Secret) =>
        $$"""
        { "Id": "{{id}}", "Name": "{{name}}", "BaseUrl": "{{baseUrl}}", "ConsumerKey": "{{key}}", "ConsumerSecret": "{{secret}}" }
        """;

    // Osobne nazwy zamiast przeciążeń: przy dwóch wersjach z params kompilator wybrałby tę z defaultId
    // i potraktowałby JSON pierwszej uczelni jako identyfikator.
    private static string ConfigWithDefault(string defaultId, params string[] universities) =>
        $$"""{ "Usos": { "DefaultUniversity": "{{defaultId}}", "Universities": [ {{string.Join(", ", universities)}} ] } }""";

    // Bez wpisu DefaultUniversity.
    private static string Config(params string[] universities) =>
        $$"""{ "Usos": { "Universities": [ {{string.Join(", ", universities)}} ] } }""";

    // Błąd danego pola zaczyna się od ścieżki "Usos:...:<pole>:" – tak testy rozpoznają, którego dotyczy.
    private static void AssertSingleError(UsosConfiguration result, string prefix)
    {
        Assert.False(result.IsValid);
        Assert.Null(result.Options);
        Assert.StartsWith(prefix, Assert.Single(result.Errors));
    }

    [Fact]
    public void Read_ValidJson_ReturnsUniversity()
    {
        var result = Read(Config(University()));

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        var university = Assert.Single(result.Options.Universities);
        Assert.Equal("polsl", university.Id);
        Assert.Equal("Politechnika Śląska", university.Name);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/"), university.BaseUrl);
        Assert.Equal(Key, university.ConsumerKey);
        Assert.Equal(Secret, university.ConsumerSecret);
        Assert.Same(university, result.Options.DefaultUniversity);
    }

    [Fact]
    public void Read_SeveralUniversities_KeepsFileOrder()
    {
        var result = Read(Config(University(id: "polsl"), University(id: "inna", baseUrl: "https://usosapi.example.edu.pl/")));

        Assert.True(result.IsValid);
        Assert.Equal(new[] { "polsl", "inna" }, result.Options.Universities.Select(u => u.Id));
    }

    [Fact]
    public void Read_NoDefaultEntry_DefaultIsFirst()
    {
        var result = Read(Config(University(id: "a"), University(id: "b")));

        Assert.True(result.IsValid);
        Assert.Equal("a", result.Options.DefaultUniversity.Id);
    }

    [Fact]
    public void Read_DefaultEntry_SelectsThatUniversity()
    {
        var result = Read(ConfigWithDefault("B", University(id: "a"), University(id: "b")));

        Assert.True(result.IsValid);
        Assert.Equal("b", result.Options.DefaultUniversity.Id);
    }

    [Fact]
    public void Read_DefaultNotOnList_ReportsError() =>
        AssertSingleError(Read(ConfigWithDefault("brak", University())), "Usos:DefaultUniversity:");

    [Fact]
    public void Read_EmptyDefault_ReportsError() =>
        AssertSingleError(Read(ConfigWithDefault("", University())), "Usos:DefaultUniversity:");

    // Domyślna wskazuje uczelnię z błędem: zgłaszamy tylko błąd tej uczelni, nie dodatkowo „brak na liście”.
    [Fact]
    public void Read_DefaultPointsToInvalidUniversity_ReportsOnlyUniversityError() =>
        AssertSingleError(Read(ConfigWithDefault("b", University(id: "a"), University(id: "b", key: ""))), $"{Second}:ConsumerKey:");

    [Fact]
    public void Read_DuplicateId_ReportsErrorIgnoringCase() =>
        AssertSingleError(Read(Config(University(id: "polsl"), University(id: "PolSl"))), $"{Second}:Id:");

    [Fact]
    public void Read_TrimsWhitespaceAroundValues()
    {
        var result = Read(Config(University(key: "  " + Key + " ", secret: " " + Secret)));

        Assert.True(result.IsValid);
        Assert.Equal(Key, result.Options.DefaultUniversity.ConsumerKey);
        Assert.Equal(Secret, result.Options.DefaultUniversity.ConsumerSecret);
    }

    [Fact]
    public void Read_NoStream_ReportsMissingFile()
    {
        var result = UsosOptionsReader.Read(null);

        Assert.False(result.IsValid);
        Assert.Equal(UsosOptionsReader.MissingFileError, Assert.Single(result.Errors));
    }

    [Fact]
    public void Read_InvalidJson_ReportsParseErrorWithoutContent()
    {
        var result = Read("{ \"Usos\": { \"Universities\": [ { \"ConsumerSecret\": \"" + Secret + "\" ");

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Contains("JSON", error);
        Assert.DoesNotContain(Secret, error);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "Inna": {} }""")]
    [InlineData("""{ "Usos": "tekst" }""")]
    [InlineData("[]")]
    public void Read_NoUsosSection_ReportsMissingSection(string json)
    {
        var result = Read(json);

        Assert.False(result.IsValid);
        Assert.Contains("\"Usos\"", Assert.Single(result.Errors));
    }

    [Theory]
    [InlineData("""{ "Usos": {} }""")]
    [InlineData("""{ "Usos": { "Universities": [] } }""")]
    [InlineData("""{ "Usos": { "Universities": {} } }""")]
    public void Read_NoUniversities_ReportsError(string json) =>
        AssertSingleError(Read(json), "Usos:Universities:");

    [Fact]
    public void Read_UniversityNotObject_ReportsError() =>
        AssertSingleError(Read(Config("\"polsl\"")), $"{First}:");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Read_EmptyConsumerKey_ReportsError(string key) =>
        AssertSingleError(Read(Config(University(key: key))), $"{First}:ConsumerKey:");

    [Fact]
    public void Read_EmptyConsumerSecret_ReportsError() =>
        AssertSingleError(Read(Config(University(secret: ""))), $"{First}:ConsumerSecret:");

    [Fact]
    public void Read_EmptyId_ReportsError() =>
        AssertSingleError(Read(Config(University(id: ""))), $"{First}:Id:");

    [Fact]
    public void Read_EmptyName_ReportsError() =>
        AssertSingleError(Read(Config(University(name: ""))), $"{First}:Name:");

    [Fact]
    public void Read_MissingField_ReportsError() =>
        AssertSingleError(
            Read(Config("""{ "Id": "polsl", "Name": "P", "BaseUrl": "https://usosapi.polsl.pl/", "ConsumerKey": "k" }""")),
            $"{First}:ConsumerSecret:");

    [Fact]
    public void Read_NonTextField_ReportsError() =>
        AssertSingleError(
            Read(Config("""{ "Id": "polsl", "Name": "P", "BaseUrl": "https://usosapi.polsl.pl/", "ConsumerKey": 123, "ConsumerSecret": "s" }""")),
            $"{First}:ConsumerKey:");

    [Theory]
    [InlineData("")]
    [InlineData("usosapi.polsl.pl/")]
    [InlineData("services/")]
    [InlineData("http://usosapi.polsl.pl/")]
    [InlineData("https://usosapi.polsl.pl/services")]
    public void Read_InvalidBaseUrl_ReportsError(string baseUrl) =>
        AssertSingleError(Read(Config(University(baseUrl: baseUrl))), $"{First}:BaseUrl:");

    // Adres bez ścieżki Uri uzupełnia o "/", więc jest poprawny.
    [Fact]
    public void Read_BaseUrlWithoutPath_IsAccepted()
    {
        var result = Read(Config(University(baseUrl: "https://usosapi.polsl.pl")));

        Assert.True(result.IsValid);
        Assert.Equal("https://usosapi.polsl.pl/", result.Options.DefaultUniversity.BaseUrl.ToString());
    }

    // Jedna uczelnia z błędem unieważnia całość, a błędy wszystkich pól i uczelni są zgłaszane naraz.
    [Fact]
    public void Read_SeveralInvalidFields_ReportsAllErrors()
    {
        var result = Read(Config(
            University(baseUrl: "http://usosapi.polsl.pl/", key: ""),
            University(id: "inna", secret: "")));

        Assert.False(result.IsValid);
        Assert.Collection(
            result.Errors,
            e => Assert.StartsWith($"{First}:BaseUrl:", e),
            e => Assert.StartsWith($"{First}:ConsumerKey:", e),
            e => Assert.StartsWith($"{Second}:ConsumerSecret:", e));
    }

    [Fact]
    public void Read_AllowsCommentsAndTrailingCommas()
    {
        var result = Read("""
            {
              // klucze z panelu deweloperskiego
              "Usos": {
                "Universities": [
                  { "Id": "polsl", "Name": "P", "BaseUrl": "https://usosapi.polsl.pl/", "ConsumerKey": "k", "ConsumerSecret": "s", },
                ],
              },
            }
            """);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Read_DoesNotCloseStream()
    {
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(Config(University())));

        UsosOptionsReader.Read(stream);

        Assert.True(stream.CanRead);
    }

    [Fact]
    public void Find_ReturnsUniversityByIdIgnoringCase()
    {
        var options = Read(Config(University(id: "a"), University(id: "b"))).Options!;

        Assert.Equal("b", options.Find("B").Id);
    }

    // Zapamiętana uczelnia mogła zniknąć z pliku – wtedy domyślna, a nie błąd.
    [Theory]
    [InlineData(null)]
    [InlineData("usunieta")]
    public void Find_UnknownOrNull_ReturnsDefault(string? id)
    {
        var options = Read(ConfigWithDefault("b", University(id: "a"), University(id: "b"))).Options!;

        Assert.Same(options.DefaultUniversity, options.Find(id));
    }

    [Fact]
    public void ToString_HidesKeyAndSecret()
    {
        var university = new UsosUniversity("polsl", "Politechnika Śląska", new Uri("https://usosapi.polsl.pl/"), Key, Secret);
        var options = new UsosOptions([university], university);

        foreach (var text in new[] { university.ToString(), options.ToString() })
        {
            Assert.Contains("polsl", text);
            Assert.Contains("https://usosapi.polsl.pl/", text);
            Assert.DoesNotContain(Key, text);
            Assert.DoesNotContain(Secret, text);
        }
    }

    // Wzorzec z repo musi pasować do kodu: jedyne błędy to puste klucze do uzupełnienia,
    // a domyślną uczelnią jest PolSl.
    [Fact]
    public void ExampleFileInRepository_DiffersOnlyByEmptyKeys()
    {
        var json = File.ReadAllText(Path.Combine(
            FindRepositoryRoot(), "src", "UsosMobile.App", "appsettings.secrets.example.json"));

        var result = Read(json);

        Assert.Collection(
            result.Errors,
            e => Assert.StartsWith($"{First}:ConsumerKey:", e),
            e => Assert.StartsWith($"{First}:ConsumerSecret:", e));

        var withKeys = Read(json.Replace("\"ConsumerKey\": \"\"", "\"ConsumerKey\": \"k\"")
            .Replace("\"ConsumerSecret\": \"\"", "\"ConsumerSecret\": \"s\""));
        Assert.True(withKeys.IsValid);
        Assert.Equal("polsl", withKeys.Options.DefaultUniversity.Id);
        Assert.Equal(new Uri("https://usosapi.polsl.pl/"), withKeys.Options.DefaultUniversity.BaseUrl);
    }

    // Katalog z USOS_mobile.slnx, szukany w górę od katalogu z testami (bin/...).
    private static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "USOS_mobile.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Nie znaleziono katalogu repozytorium (USOS_mobile.slnx).");
    }
}
