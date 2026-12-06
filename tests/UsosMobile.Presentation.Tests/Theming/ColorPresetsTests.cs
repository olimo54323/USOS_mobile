using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Theming;

namespace UsosMobile.Presentation.Tests.Theming;

public class ColorPresetsTests
{
    // Pary tekst/tło używane w stylach i w planie zajęć. WCAG AA: tekst ≥ 4.5:1.
    private static readonly (ColorRole Text, ColorRole Background)[] TextPairs =
    [
        (ColorRole.OnPrimary, ColorRole.Primary),
        (ColorRole.OnPrimaryContainer, ColorRole.PrimaryContainer),
        (ColorRole.OnSecondary, ColorRole.Secondary),
        (ColorRole.OnSurface, ColorRole.Surface),
        (ColorRole.OnSurfaceVariant, ColorRole.Surface),
        (ColorRole.OnSurfaceVariant, ColorRole.SurfaceVariant),
        (ColorRole.OnSurface, ColorRole.SurfaceContainer),
        (ColorRole.OnSurfaceVariant, ColorRole.SurfaceContainer), // nieaktywna zakładka
        (ColorRole.Primary, ColorRole.SurfaceContainer),          // aktywna zakładka
        (ColorRole.OnError, ColorRole.Error),
        (ColorRole.OnClass, ColorRole.ClassLecture),
        (ColorRole.OnClass, ColorRole.ClassLab),
        (ColorRole.OnClass, ColorRole.ClassExercise),
        (ColorRole.OnClass, ColorRole.ClassSeminar),
        (ColorRole.OnClass, ColorRole.ClassOther),
    ];

    public static TheoryData<string, bool> AllSchemes()
    {
        var data = new TheoryData<string, bool>();
        foreach (var preset in ColorPresets.All)
        {
            data.Add(preset.Id, false);
            data.Add(preset.Id, true);
        }

        return data;
    }

    [Fact]
    public void All_HaveUniqueIds()
    {
        var ids = ColorPresets.All.Select(p => p.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData(null, ColorPresets.BlueId)]
    [InlineData("nieznany", ColorPresets.BlueId)]
    [InlineData(ColorPresets.GreenId, ColorPresets.GreenId)]
    public void Find_ReturnsPresetOrDefault(string? id, string expectedId)
    {
        Assert.Equal(expectedId, ColorPresets.Find(id).Id);
    }

    // Jeden przypadek na schemat; komunikat wymienia wszystkie pary poniżej progu naraz.
    [Theory]
    [MemberData(nameof(AllSchemes))]
    public void Scheme_MeetsWcagContrast(string presetId, bool dark)
    {
        var preset = ColorPresets.Find(presetId);
        var scheme = dark ? preset.Dark : preset.Light;
        var failures = new List<string>();

        foreach (var (text, background) in TextPairs)
        {
            var ratio = RgbColor.ContrastRatio(scheme[text], scheme[background]);
            if (ratio < 4.5)
            {
                failures.Add($"{text} na {background}: {ratio:F2} < 4.5");
            }
        }

        // Obramowania to elementy nietekstowe: WCAG 1.4.11 wymaga ≥ 3:1.
        var outline = RgbColor.ContrastRatio(scheme[ColorRole.Outline], scheme[ColorRole.Surface]);
        if (outline < 3.0)
        {
            failures.Add($"Outline na Surface: {outline:F2} < 3.0");
        }

        Assert.Empty(failures);
    }

    [Fact]
    public void Resolve_KnownPresetAndDarkMode_ReturnsPresetDarkScheme()
    {
        var scheme = ThemeResolver.Resolve(ThemeMode.Dark, ColorPresets.GreenId, systemIsDark: false);

        Assert.Same(ColorPresets.Find(ColorPresets.GreenId).Dark, scheme);
    }

    [Fact]
    public void Resolve_NoPresetAndSystemDark_ReturnsDefaultDarkScheme()
    {
        var scheme = ThemeResolver.Resolve(ThemeMode.System, presetId: null, systemIsDark: true);

        Assert.Same(ColorPresets.Default.Dark, scheme);
    }
}
