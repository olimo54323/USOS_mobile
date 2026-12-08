using UsosMobile.Core.Timetable;

namespace UsosMobile.Core.Tests.Timetable;

public class CachedWeekTests
{
    [Theory]
    [InlineData(359, false)]
    [InlineData(360, false)]  // dokładnie 6 h – jeszcze świeży
    [InlineData(361, true)]
    public void IsStale_Po6Godzinach(int minutesLater, bool expected)
    {
        var fetchedAt = new DateTimeOffset(2026, 10, 5, 8, 0, 0, TimeSpan.Zero);
        var week = new CachedWeek(new DateOnly(2026, 10, 5), fetchedAt, []);

        Assert.Equal(expected, week.IsStale(fetchedAt.AddMinutes(minutesLater)));
    }
}
