namespace UsosMobile.Presentation.Theming;

/// <summary>
/// Katalog presetów kolorów. Role Material 3 pochodzą z eksportu Material Theme Builder
/// (schematy <c>light</c> i <c>dark</c>, kolor źródłowy podany przy każdym presecie);
/// kolory typów zajęć są wspólne dla wszystkich presetów.
/// </summary>
/// <remarks>
/// Kontrast każdej pary tekst/tło sprawdzają testy (<c>ColorPresetsTests</c>), więc zmiana wartości,
/// która psuje czytelność, zatrzyma build w CI.
/// </remarks>
public static class ColorPresets
{
    /// <summary>Id presetu niebieskiego (domyślnego).</summary>
    public const string BlueId = "blue";

    /// <summary>Id presetu zielonego.</summary>
    public const string GreenId = "green";

    /// <summary>Id presetu fioletowego.</summary>
    public const string PurpleId = "purple";

    /// <summary>Wszystkie presety w kolejności wyświetlania.</summary>
    public static IReadOnlyList<ColorPreset> All { get; } =
    [
        // Kolor źródłowy #1565C0.
        new(BlueId, "Preset_Blue",
            Light: Scheme(ClassLight,
                primary: "#405F90", onPrimary: "#FFFFFF", primaryContainer: "#D6E3FF", onPrimaryContainer: "#274777",
                secondary: "#555F71", onSecondary: "#FFFFFF",
                surface: "#F9F9FF", onSurface: "#191C20", surfaceVariant: "#E0E2EC", onSurfaceVariant: "#44474E",
                surfaceContainer: "#EDEDF4", outline: "#74777F", error: "#BA1A1A", onError: "#FFFFFF"),
            Dark: Scheme(ClassDark,
                primary: "#A9C7FF", onPrimary: "#08305F", primaryContainer: "#274777", onPrimaryContainer: "#D6E3FF",
                secondary: "#BDC7DC", onSecondary: "#283141",
                surface: "#111318", onSurface: "#E2E2E9", surfaceVariant: "#44474E", onSurfaceVariant: "#C4C6CF",
                surfaceContainer: "#1D2024", outline: "#8E9099", error: "#FFB4AB", onError: "#690005")),

        // Kolor źródłowy #2E7D32.
        new(GreenId, "Preset_Green",
            Light: Scheme(ClassLight,
                primary: "#3C6939", onPrimary: "#FFFFFF", primaryContainer: "#BCF0B4", onPrimaryContainer: "#245024",
                secondary: "#52634F", onSecondary: "#FFFFFF",
                surface: "#F7FBF1", onSurface: "#191D17", surfaceVariant: "#DEE5D8", onSurfaceVariant: "#424940",
                surfaceContainer: "#ECEFE6", outline: "#72796F", error: "#BA1A1A", onError: "#FFFFFF"),
            Dark: Scheme(ClassDark,
                primary: "#A1D39A", onPrimary: "#0A390F", primaryContainer: "#245024", onPrimaryContainer: "#BCF0B4",
                secondary: "#BACCB3", onSecondary: "#253423",
                surface: "#10140F", onSurface: "#E0E4DB", surfaceVariant: "#424940", onSurfaceVariant: "#C2C9BD",
                surfaceContainer: "#1D211B", outline: "#8C9388", error: "#FFB4AB", onError: "#690005")),

        // Kolor źródłowy #6750A4.
        new(PurpleId, "Preset_Purple",
            Light: Scheme(ClassLight,
                primary: "#65558F", onPrimary: "#FFFFFF", primaryContainer: "#E9DDFF", onPrimaryContainer: "#4D3D75",
                secondary: "#625B71", onSecondary: "#FFFFFF",
                surface: "#FDF7FF", onSurface: "#1D1B20", surfaceVariant: "#E7E0EB", onSurfaceVariant: "#49454E",
                surfaceContainer: "#F2ECF4", outline: "#7A757F", error: "#BA1A1A", onError: "#FFFFFF"),
            Dark: Scheme(ClassDark,
                primary: "#CFBDFE", onPrimary: "#36275D", primaryContainer: "#4D3D75", onPrimaryContainer: "#E9DDFF",
                secondary: "#CBC2DB", onSecondary: "#332D41",
                surface: "#141218", onSurface: "#E6E0E9", surfaceVariant: "#49454E", onSurfaceVariant: "#CAC4CF",
                surfaceContainer: "#211F24", outline: "#948F99", error: "#FFB4AB", onError: "#690005")),
    ];

    /// <summary>Preset domyślny (niebieski).</summary>
    public static ColorPreset Default => All[0];

    /// <summary>Preset o podanym Id; nieznany lub <see langword="null"/> → <see cref="Default"/>.</summary>
    /// <param name="id">Id presetu z ustawień.</param>
    public static ColorPreset Find(string? id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.Ordinal)) ?? Default;

    // Kolory typów zajęć: w jasnym motywie pastelowe tła z ciemnym tekstem, w ciemnym – głębokie tła
    // z jasnym tekstem. Barwy rozróżnialne między sobą: pomarańcz, niebieski, zieleń, fiolet, szarość.
    // Właściwości (=>), nie pola: pola statyczne inicjalizują się w kolejności w pliku, a All (wyżej)
    // używa tych słowników – jako pola byłyby jeszcze null.
    private static Dictionary<ColorRole, string> ClassLight => new()
    {
        [ColorRole.ClassLecture] = "#FFDCC2",
        [ColorRole.ClassLab] = "#C8E6FF",
        [ColorRole.ClassExercise] = "#D4F0C4",
        [ColorRole.ClassSeminar] = "#F0D9FF",
        [ColorRole.ClassOther] = "#E4E2E6",
        [ColorRole.OnClass] = "#1B1B1F",
    };

    private static Dictionary<ColorRole, string> ClassDark => new()
    {
        [ColorRole.ClassLecture] = "#6B3A12",
        [ColorRole.ClassLab] = "#10466B",
        [ColorRole.ClassExercise] = "#2B5420",
        [ColorRole.ClassSeminar] = "#573A70",
        [ColorRole.ClassOther] = "#46464F",
        [ColorRole.OnClass] = "#F1F0F4",
    };

    private static ColorScheme Scheme(
        Dictionary<ColorRole, string> classColors,
        string primary, string onPrimary, string primaryContainer, string onPrimaryContainer,
        string secondary, string onSecondary,
        string surface, string onSurface, string surfaceVariant, string onSurfaceVariant,
        string surfaceContainer, string outline, string error, string onError)
    {
        var colors = new Dictionary<ColorRole, string>(classColors)
        {
            [ColorRole.Primary] = primary,
            [ColorRole.OnPrimary] = onPrimary,
            [ColorRole.PrimaryContainer] = primaryContainer,
            [ColorRole.OnPrimaryContainer] = onPrimaryContainer,
            [ColorRole.Secondary] = secondary,
            [ColorRole.OnSecondary] = onSecondary,
            [ColorRole.Surface] = surface,
            [ColorRole.OnSurface] = onSurface,
            [ColorRole.SurfaceVariant] = surfaceVariant,
            [ColorRole.OnSurfaceVariant] = onSurfaceVariant,
            [ColorRole.SurfaceContainer] = surfaceContainer,
            [ColorRole.Outline] = outline,
            [ColorRole.Error] = error,
            [ColorRole.OnError] = onError,
        };

        return new ColorScheme(colors);
    }
}
