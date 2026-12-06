using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Theming;

namespace UsosMobile.Presentation.Tests.Theming;

public class ThemeResolverTests
{
    [Theory]
    [InlineData(ThemeMode.Light, false, false)]
    [InlineData(ThemeMode.Light, true, false)]
    [InlineData(ThemeMode.Dark, false, true)]
    [InlineData(ThemeMode.Dark, true, true)]
    [InlineData(ThemeMode.System, false, false)]
    [InlineData(ThemeMode.System, true, true)]
    public void UseDark_FollowsModeOrSystem(ThemeMode mode, bool systemIsDark, bool expected)
    {
        Assert.Equal(expected, ThemeResolver.UseDark(mode, systemIsDark));
    }
}
