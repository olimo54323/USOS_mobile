using UsosMobile.Core.Tests.Settings;
using UsosMobile.Core.Timetable;

namespace UsosMobile.Core.Tests.Timetable;

public class SemesterParitySettingsTests
{
    private static readonly Semester Winter = new(2026, SemesterSeason.Winter);
    private static readonly Semester Summer = new(2026, SemesterSeason.Summer);

    private readonly InMemorySettingsStore _store = new();

    [Fact]
    public void BrakWpisu_Automatycznie()
    {
        Assert.Equal(ParitySetting.Auto, new SemesterParitySettings(_store).Get(Winter));
    }

    [Fact]
    public void ZapisIOdczyt_OsobnoDlaKazdegoSemestru()
    {
        var settings = new SemesterParitySettings(_store);

        settings.Set(Winter, ParitySetting.StartsEven);

        Assert.Equal(ParitySetting.StartsEven, settings.Get(Winter));
        Assert.Equal(ParitySetting.Auto, settings.Get(Summer));
        Assert.Equal("StartsEven", _store.Values["timetable.parity.2026-Z"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("śmieci")]
    [InlineData("2")]
    [InlineData("99")]
    public void NieznanaWartosc_Automatycznie(string stored)
    {
        _store.Values["timetable.parity.2026-Z"] = stored;

        Assert.Equal(ParitySetting.Auto, new SemesterParitySettings(_store).Get(Winter));
    }
}
