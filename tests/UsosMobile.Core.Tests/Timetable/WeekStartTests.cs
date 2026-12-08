using UsosMobile.Core.Timetable;

namespace UsosMobile.Core.Tests.Timetable;

public class WeekStartTests
{
    [Theory]
    [InlineData(5)]   // poniedziałek
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]  // niedziela
    public void Of_KazdyDzienTygodnia_TenSamPoniedzialek(int day)
    {
        Assert.Equal(new DateOnly(2026, 10, 5), WeekStart.Of(new DateOnly(2026, 10, day)));
    }

    [Fact]
    public void Of_TydzienNaPrzelomieRoku()
    {
        Assert.Equal(new DateOnly(2026, 12, 28), WeekStart.Of(new DateOnly(2027, 1, 3)));
    }
}
