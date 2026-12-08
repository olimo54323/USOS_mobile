using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Timetable;
using static UsosMobile.Presentation.Tests.Timetable.TimetableTestData;

namespace UsosMobile.Presentation.Tests.Timetable;

public class WeekGeometryTests
{
    // Tydzień 5–11.10.2026; szerokość 540 → kolumna godzin 40 + 5 dni po 100; oś 8–18 → 10 h po 56.
    private static readonly DateOnly Monday = new(2026, 10, 5);
    private const double Width = 540;
    private const int Precision = 6;

    private readonly FakeLocalizationService _localization = new();

    private TimetableItemViewModel Item(int day, int startHour, int startMinute, int endHour, int endMinute) =>
        new(At(2026, 10, day, startHour, startMinute, endHour, endMinute), _localization);

    private static WeekGeometry Week(params TimetableItemViewModel[] items) =>
        new(WeekLayout.Arrange(Monday, items, TimetableViewMode.Week, Monday), Width);

    private static void AssertRect(ViewRect expected, ViewRect actual)
    {
        Assert.Equal(expected.X, actual.X, Precision);
        Assert.Equal(expected.Y, actual.Y, Precision);
        Assert.Equal(expected.Width, actual.Width, Precision);
        Assert.Equal(expected.Height, actual.Height, Precision);
    }

    [Fact]
    public void Wymiary_KolumnyIGodziny()
    {
        var geometry = Week();

        Assert.Equal(100, geometry.DayWidth, Precision);
        Assert.Equal(36 + 10 * 56, geometry.Height, Precision);
        Assert.Equal(40, geometry.DayX(0), Precision);
        Assert.Equal(240, geometry.DayX(2), Precision);
        Assert.Equal(36, geometry.HourY(8), Precision);
        Assert.Equal(36 + 10 * 56, geometry.HourY(18), Precision);
    }

    [Fact]
    public void Blok_PolozenieZOdstepem()
    {
        // Środa 10:00–11:30: kolumna 2, 2 h od początku osi, 1,5 h wysokości; odstęp 1 z każdej strony.
        var geometry = Week(Item(7, 10, 0, 11, 30));

        var block = Assert.Single(geometry.Blocks);
        AssertRect(new ViewRect(241, 36 + 112 + 1, 98, 84 - 2), block.Bounds);
    }

    [Fact]
    public void NachodzaceZajecia_ObokSiebie()
    {
        var geometry = Week(Item(7, 10, 0, 11, 30), Item(7, 11, 0, 12, 0));

        Assert.Equal(2, geometry.Blocks.Count);
        AssertRect(new ViewRect(241, 149, 48, 82), geometry.Blocks[0].Bounds);
        AssertRect(new ViewRect(291, 36 + 168 + 1, 48, 56 - 2), geometry.Blocks[1].Bounds);
    }

    [Fact]
    public void Trafienie_BlokKrawedzIPustePole()
    {
        var lecture = Item(7, 10, 0, 11, 30);
        var geometry = Week(lecture);

        Assert.Same(lecture, geometry.HitTest(290, 190)?.Item);
        Assert.Same(lecture, geometry.HitTest(241, 149)?.Item);  // róg bloku
        Assert.Null(geometry.HitTest(240.5, 190));                // odstęp przy linii dnia
        Assert.Null(geometry.HitTest(140, 190));                  // wtorek, pusto
        Assert.Null(geometry.HitTest(20, 190));                   // kolumna godzin
    }

    [Fact]
    public void Trafienie_NachodzaceZajecia_WlasciwaPodkolumna()
    {
        var first = Item(7, 10, 0, 11, 30);
        var second = Item(7, 11, 0, 12, 0);
        var geometry = Week(first, second);

        Assert.Same(first, geometry.HitTest(260, 220)?.Item);
        Assert.Same(second, geometry.HitTest(310, 220)?.Item);
    }

    [Fact]
    public void NaglowekDnia_DzienPodPalcem()
    {
        var geometry = Week();

        Assert.Equal(new DateOnly(2026, 10, 7), geometry.DayHeaderAt(290, 10));
        Assert.Equal(new DateOnly(2026, 10, 9), geometry.DayHeaderAt(539, 10));
        Assert.Null(geometry.DayHeaderAt(20, 10));   // kolumna godzin
        Assert.Null(geometry.DayHeaderAt(290, 60));  // pod nagłówkiem
    }

    [Fact]
    public void LiniaTeraz_TylkoWPokazanymDniuIZakresieGodzin()
    {
        var geometry = Week();

        var line = geometry.NowLine(new DateTime(2026, 10, 7, 10, 30, 0));
        Assert.NotNull(line);
        Assert.Equal(2, line.Value.DayIndex);
        Assert.Equal(36 + 2.5 * 56, line.Value.Y, Precision);

        Assert.Null(geometry.NowLine(new DateTime(2026, 10, 7, 7, 0, 0)));   // przed osią
        Assert.Null(geometry.NowLine(new DateTime(2026, 10, 7, 19, 0, 0)));  // po osi
        Assert.Null(geometry.NowLine(new DateTime(2026, 10, 10, 10, 0, 0))); // sobota niepokazana
        Assert.Null(geometry.NowLine(new DateTime(2026, 10, 14, 10, 0, 0))); // inny tydzień
    }

    [Fact]
    public void TrybDnia_JednaKolumnaNaCalaSzerokosc()
    {
        var item = Item(7, 10, 0, 11, 30);
        var geometry = new WeekGeometry(
            WeekLayout.Arrange(Monday, [item], TimetableViewMode.Day, new DateOnly(2026, 10, 7)), Width);

        Assert.Equal(500, geometry.DayWidth, Precision);
        AssertRect(new ViewRect(41, 149, 498, 82), Assert.Single(geometry.Blocks).Bounds);
    }

    [Fact]
    public void ZerowaSzerokosc_BezBledu()
    {
        var geometry = new WeekGeometry(
            WeekLayout.Arrange(Monday, [Item(7, 10, 0, 11, 30)], TimetableViewMode.Week, Monday), 0);

        Assert.Equal(0, geometry.DayWidth);
        Assert.Equal(0, Assert.Single(geometry.Blocks).Bounds.Width);
        Assert.Null(geometry.DayHeaderAt(10, 10));
    }
}
