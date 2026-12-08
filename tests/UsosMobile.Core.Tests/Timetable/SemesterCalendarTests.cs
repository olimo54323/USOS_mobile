using UsosMobile.Core.Timetable;

namespace UsosMobile.Core.Tests.Timetable;

public class SemesterCalendarTests
{
    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    [Theory]
    // 1.10.2026 to czwartek: tydzień 28.09–4.10 jest pierwszy (w kalendarzu ISO – 40.).
    [InlineData(2026, 9, 28, "2026-Z", 1)]
    [InlineData(2026, 10, 1, "2026-Z", 1)]
    [InlineData(2026, 10, 4, "2026-Z", 1)]
    [InlineData(2026, 10, 5, "2026-Z", 2)]
    // Przełom roku w tym samym semestrze: 28.12.2026 – 3.01.2027 to tydzień 14.
    [InlineData(2026, 12, 31, "2026-Z", 14)]
    [InlineData(2027, 1, 1, "2026-Z", 14)]
    // 28.02.2027 (niedziela) jeszcze zimowy; 1.03.2027 (poniedziałek) to tydzień 1 letniego.
    [InlineData(2027, 2, 28, "2026-Z", 22)]
    [InlineData(2027, 3, 1, "2026-L", 1)]
    // 30.09.2027 (czwartek): 1.10.2027 to piątek, więc tydzień 27.09–3.10 jest już pierwszym zimowego.
    [InlineData(2027, 9, 26, "2026-L", 30)]
    [InlineData(2027, 9, 30, "2027-Z", 1)]
    public void For_SemestrINumerTygodnia(int year, int month, int day, string expectedId, int expectedWeek)
    {
        var date = D(year, month, day);

        var semester = SemesterCalendar.For(date);

        Assert.Equal(expectedId, semester.Id);
        Assert.Equal(expectedWeek, semester.WeekNumberOf(date));
    }

    [Theory]
    // 1.03.2025 – sobota, 1.03.2026 i 1.10.2028 – niedziele: tydzień 1 od następnego poniedziałku,
    // a sam weekend należy jeszcze do poprzedniego semestru.
    [InlineData(2025, 3, 1, "2024-Z", 2025, 3, 3)]
    [InlineData(2026, 3, 1, "2025-Z", 2026, 3, 2)]
    [InlineData(2028, 10, 1, "2027-L", 2028, 10, 2)]
    public void For_PoczatekWWeekend_Tydzien1OdPoniedzialku(
        int year, int month, int day, string expectedId, int mondayYear, int mondayMonth, int mondayDay)
    {
        var semester = SemesterCalendar.For(D(year, month, day));

        Assert.Equal(expectedId, semester.Id);
        Assert.Equal(D(mondayYear, mondayMonth, mondayDay), semester.Next().FirstWeekMonday);
        Assert.Equal(1, semester.Next().WeekNumberOf(D(mondayYear, mondayMonth, mondayDay)));
    }

    [Fact]
    public void For_RokPrzestepny_29LutegoWTygodniu1Letniego()
    {
        // 1.03.2028 to środa, więc tydzień 1 letniego to 28.02–5.03.2028.
        var semester = SemesterCalendar.For(D(2028, 2, 29));

        Assert.Equal("2027-L", semester.Id);
        Assert.Equal(1, semester.WeekNumberOf(D(2028, 2, 29)));
    }

    [Fact]
    public void Semester_GraniceSaCiagle()
    {
        var winter = new Semester(2026, SemesterSeason.Winter);

        Assert.Equal(D(2026, 9, 28), winter.FirstWeekMonday);
        Assert.Equal(D(2027, 2, 28), winter.LastDay);
        Assert.Equal(winter.LastDay.AddDays(1), winter.Next().FirstWeekMonday);
        Assert.Equal(winter, winter.Next().Previous());
    }

    [Fact]
    public void WeekNumberOf_DzienSpozaSemestru_Wyjatek()
    {
        var winter = new Semester(2026, SemesterSeason.Winter);

        Assert.Throws<ArgumentOutOfRangeException>(() => winter.WeekNumberOf(D(2027, 3, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => winter.WeekNumberOf(D(2026, 9, 27)));
    }
}
