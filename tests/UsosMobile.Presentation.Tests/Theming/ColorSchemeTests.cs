using UsosMobile.Presentation.Theming;

namespace UsosMobile.Presentation.Tests.Theming;

public class ColorSchemeTests
{
    private static Dictionary<ColorRole, string> AllRoles(string hex) =>
        Enum.GetValues<ColorRole>().ToDictionary(role => role, _ => hex);

    [Fact]
    public void Constructor_AllRoles_ParsesColors()
    {
        var scheme = new ColorScheme(AllRoles("#112233"));

        Assert.Equal(RgbColor.Parse("#112233"), scheme[ColorRole.Primary]);
        Assert.Equal(Enum.GetValues<ColorRole>().Length, scheme.Colors.Count);
    }

    [Fact]
    public void Constructor_MissingRole_Throws()
    {
        var colors = AllRoles("#112233");
        colors.Remove(ColorRole.OnClass);

        var ex = Assert.Throws<ArgumentException>(() => new ColorScheme(colors));

        Assert.Contains(nameof(ColorRole.OnClass), ex.Message);
    }

    [Fact]
    public void Constructor_InvalidColor_Throws()
    {
        var colors = AllRoles("#112233");
        colors[ColorRole.Surface] = "bialy";

        Assert.Throws<FormatException>(() => new ColorScheme(colors));
    }
}
