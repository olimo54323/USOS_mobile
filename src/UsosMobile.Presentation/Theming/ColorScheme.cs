namespace UsosMobile.Presentation.Theming;

/// <summary>
/// Komplet kolorów jednego wariantu motywu (jasnego albo ciemnego).
/// Konstruktor wymaga wszystkich ról, więc niekompletny schemat nie powstanie.
/// </summary>
public sealed class ColorScheme
{
    private readonly Dictionary<ColorRole, RgbColor> _colors;

    /// <summary>Tworzy schemat z kolorów zapisanych jako <c>#RRGGBB</c>.</summary>
    /// <param name="colors">Kolor dla każdej roli <see cref="ColorRole"/>.</param>
    /// <exception cref="ArgumentException">Brakuje którejś roli.</exception>
    /// <exception cref="FormatException">Któryś kolor ma zły format.</exception>
    public ColorScheme(IReadOnlyDictionary<ColorRole, string> colors)
    {
        ArgumentNullException.ThrowIfNull(colors);

        var missing = Enum.GetValues<ColorRole>().Where(role => !colors.ContainsKey(role)).ToList();
        if (missing.Count > 0)
        {
            throw new ArgumentException($"Brak kolorów dla ról: {string.Join(", ", missing)}.", nameof(colors));
        }

        _colors = colors.ToDictionary(pair => pair.Key, pair => RgbColor.Parse(pair.Value));
    }

    /// <summary>Kolor danej roli.</summary>
    public RgbColor this[ColorRole role] => _colors[role];

    /// <summary>Wszystkie role z kolorami.</summary>
    public IReadOnlyDictionary<ColorRole, RgbColor> Colors => _colors;
}
