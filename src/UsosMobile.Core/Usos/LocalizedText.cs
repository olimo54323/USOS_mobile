namespace UsosMobile.Core.Usos;

/// <summary>
/// Tekst w dwóch językach z USOS (typ <c>LangDict</c>: klucze <c>pl</c> i <c>en</c>, wartości mogą być puste).
/// </summary>
/// <param name="Pl">Tekst po polsku (pusty, gdy USOS go nie ma).</param>
/// <param name="En">Tekst po angielsku (pusty, gdy USOS go nie ma).</param>
public sealed record LocalizedText(string Pl, string En)
{
    /// <summary>
    /// Tekst w podanym języku; gdy w nim pusty – w drugim języku (lepszy tekst w innym języku niż pusta etykieta).
    /// </summary>
    /// <param name="languageCode">Kod języka: <c>pl</c> albo <c>en</c> (inne traktowane jak <c>pl</c>).</param>
    public string Get(string languageCode)
    {
        var (preferred, fallback) = string.Equals(languageCode, "en", StringComparison.OrdinalIgnoreCase)
            ? (En, Pl)
            : (Pl, En);

        return string.IsNullOrWhiteSpace(preferred) ? fallback : preferred;
    }
}
