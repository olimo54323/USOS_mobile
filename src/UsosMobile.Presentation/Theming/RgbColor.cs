using System.Globalization;

namespace UsosMobile.Presentation.Theming;

/// <summary>
/// Kolor RGB (bez przezroczystości) z obliczeniami kontrastu według WCAG 2.x.
/// Niezależny od MAUI, więc presety i ich kontrast da się testować w xUnit.
/// </summary>
public readonly record struct RgbColor(byte R, byte G, byte B)
{
    /// <summary>Parsuje kolor w formacie <c>#RRGGBB</c> lub <c>RRGGBB</c>.</summary>
    /// <exception cref="FormatException">Tekst nie jest kolorem w tym formacie.</exception>
    public static RgbColor Parse(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);

        var digits = hex.StartsWith('#') ? hex[1..] : hex;
        if (digits.Length != 6 || !int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
        {
            throw new FormatException($"Nieprawidłowy kolor: '{hex}'. Oczekiwano #RRGGBB.");
        }

        return new RgbColor((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    /// <summary>Zapis w formacie <c>#RRGGBB</c>.</summary>
    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

    /// <summary>
    /// Luminancja względna (0 = czarny, 1 = biały) według definicji WCAG 2.x:
    /// kanały sRGB zamienione na wartości liniowe i zważone czułością oka (najbardziej na zielony).
    /// </summary>
    public double RelativeLuminance =>
        (0.2126 * Linearize(R)) + (0.7152 * Linearize(G)) + (0.0722 * Linearize(B));

    /// <summary>
    /// Współczynnik kontrastu dwóch kolorów, od 1:1 (identyczne) do 21:1 (czarny na białym).
    /// WCAG AA wymaga ≥ 4.5 dla zwykłego tekstu i ≥ 3 dla elementów nietekstowych.
    /// </summary>
    public static double ContrastRatio(RgbColor a, RgbColor b)
    {
        var la = a.RelativeLuminance;
        var lb = b.RelativeLuminance;
        var (lighter, darker) = la >= lb ? (la, lb) : (lb, la);
        return (lighter + 0.05) / (darker + 0.05);
    }

    // sRGB → wartość liniowa: monitory zapisują jasność nieliniowo (gamma), kontrast liczymy na liniowej.
    private static double Linearize(byte channel)
    {
        var c = channel / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
