namespace UsosMobile.Api.Configuration;

/// <summary>
/// Odczyt zaciemnionego pliku sekretów <c>appsettings.secrets.bin</c>, który krok „Zaciemnienie sekretów USOS”
/// w <c>.github/workflows/release.yml</c> tworzy z <c>appsettings.secrets.json</c> przy każdym wydaniu.
/// </summary>
/// <remarks>
/// <para>
/// Format: bajt wersji (<see cref="FormatVersion"/>), losowa maska <see cref="MaskLength"/> bajtów, a dalej JSON
/// (UTF-8) XOR maska powtarzana cyklicznie (bajt <c>i</c> treści z bajtem <c>i % 32</c> maski). Maska jest
/// losowana przy każdym budowaniu wydania, więc każde wydanie ma inne bajty.
/// </para>
/// <para>
/// To nie jest szyfrowanie: maska leży obok danych. Cel to tylko brak klucza konsumenta jawnym tekstem w APK,
/// czyli ochrona przed automatycznymi skanerami (wyszukiwanie tekstu), a nie przed celowym atakiem – OAuth 1.0a
/// podpisuje każde zapytanie sekretem, więc bez własnego serwera klucza nie da się ukryć.
/// </para>
/// </remarks>
public static class UsosSecretsObfuscation
{
    /// <summary>Jedyna obsługiwana wersja formatu (pierwszy bajt pliku).</summary>
    public const byte FormatVersion = 1;

    /// <summary>Długość maski w bajtach.</summary>
    public const int MaskLength = 32;

    /// <summary>Komunikat dla pliku krótszego niż nagłówek (wersja + maska).</summary>
    public const string TooShortError = "Plik appsettings.secrets.bin jest za krótki (brak nagłówka).";

    /// <summary>Komunikat dla nieznanej wersji formatu.</summary>
    public const string UnknownVersionError = "Plik appsettings.secrets.bin ma nieznaną wersję formatu.";

    private const int HeaderLength = 1 + MaskLength;

    /// <summary>Odtwarza JSON z zaciemnionego pliku. Strumienia wejściowego nie zamyka.</summary>
    /// <param name="obfuscated">Zawartość <c>appsettings.secrets.bin</c>.</param>
    /// <returns>Strumień z JSON-em (UTF-8), ustawiony na początku.</returns>
    /// <exception cref="InvalidDataException">Plik za krótki albo nieznana wersja; komunikat bez wartości z pliku.</exception>
    public static MemoryStream Reveal(Stream obfuscated)
    {
        ArgumentNullException.ThrowIfNull(obfuscated);

        using var buffer = new MemoryStream();
        obfuscated.CopyTo(buffer);
        var data = buffer.GetBuffer();
        var length = (int)buffer.Length;

        if (length < HeaderLength)
        {
            throw new InvalidDataException(TooShortError);
        }

        if (data[0] != FormatVersion)
        {
            throw new InvalidDataException(UnknownVersionError);
        }

        var json = new byte[length - HeaderLength];
        for (var i = 0; i < json.Length; i++)
        {
            json[i] = (byte)(data[HeaderLength + i] ^ data[1 + (i % MaskLength)]);
        }

        return new MemoryStream(json, writable: false);
    }

    /// <summary>Czyta konfigurację z zaciemnionego pliku: <see cref="Reveal"/>, potem <see cref="UsosOptionsReader.Read"/>.</summary>
    /// <param name="obfuscated">Zawartość <c>appsettings.secrets.bin</c>.</param>
    /// <returns>Konfiguracja; błąd formatu to <see cref="UsosConfiguration.Invalid"/> (bez wyjątku).</returns>
    public static UsosConfiguration Read(Stream obfuscated)
    {
        MemoryStream json;
        try
        {
            json = Reveal(obfuscated);
        }
        catch (InvalidDataException e)
        {
            return UsosConfiguration.Invalid([e.Message]);
        }

        using (json)
        {
            return UsosOptionsReader.Read(json);
        }
    }
}
