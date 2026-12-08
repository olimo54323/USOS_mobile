using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Timetable;
using static UsosMobile.Presentation.Tests.Timetable.TimetableTestData;

namespace UsosMobile.Presentation.Tests.Timetable;

public class WeekLayoutTests
{
    // Tydzień 5–11.10.2026 (poniedziałek–niedziela).
    private static readonly DateOnly Monday = new(2026, 10, 5);

    private readonly FakeLocalizationService _localization = new();

    private TimetableItemViewModel Item(int day, int startHour, int startMinute, int endHour, int endMinute) =>
        new(At(2026, 10, day, startHour, startMinute, endHour, endMinute), _localization);

    private static WeekLayoutResult Week(params TimetableItemViewModel[] items) =>
        WeekLayout.Arrange(Monday, items, TimetableViewMode.Week, Monday);

    [Fact]
    public void PustyTydzien_PonPtOd8Do18()
    {
        var layout = Week();

        Assert.Equal(Enumerable.Range(0, 5).Select(Monday.AddDays), layout.Days);
        Assert.Equal((8, 18), (layout.FirstHour, layout.LastHour));
        Assert.Empty(layout.Blocks);
    }

    [Fact]
    public void ZajeciaBezNakladania_PolozenieIWysokosc()
    {
        var layout = Week(Item(5, 8, 0, 9, 30), Item(7, 10, 0, 11, 30));

        var monday = layout.Blocks[0];
        Assert.Equal((0, 0.0, 0.15, 0, 1), (monday.DayIndex, monday.Top, monday.Height, monday.Lane, monday.LaneCount));
        var wednesday = layout.Blocks[1];
        Assert.Equal((2, 0.2, 1), (wednesday.DayIndex, wednesday.Top, wednesday.LaneCount));
    }

    [Fact]
    public void DwaNachodzace_ObokSiebie()
    {
        var layout = Week(Item(5, 8, 0, 9, 30), Item(5, 9, 0, 10, 30));

        Assert.Equal(new[] { (0, 2), (1, 2) }, layout.Blocks.Select(b => (b.Lane, b.LaneCount)));
    }

    [Fact]
    public void Stykajace_NieNachodza()
    {
        var layout = Week(Item(5, 8, 0, 9, 30), Item(5, 9, 30, 11, 0));

        Assert.All(layout.Blocks, b => Assert.Equal((0, 1), (b.Lane, b.LaneCount)));
    }

    [Fact]
    public void Lancuch_TrzeciWracaDoPierwszejKolumny()
    {
        // A 8–10, B 9–11, C 10–12: C zaczyna się po A, ale przed końcem B – ta sama grupa, dwie kolumny.
        var layout = Week(Item(5, 8, 0, 10, 0), Item(5, 9, 0, 11, 0), Item(5, 10, 0, 12, 0));

        Assert.Equal(new[] { (0, 2), (1, 2), (0, 2) }, layout.Blocks.Select(b => (b.Lane, b.LaneCount)));
    }

    [Fact]
    public void TrzyNaraz_TrzyKolumny()
    {
        var layout = Week(Item(5, 8, 0, 10, 0), Item(5, 8, 30, 10, 0), Item(5, 9, 0, 10, 0));

        Assert.Equal(new[] { 0, 1, 2 }, layout.Blocks.Select(b => b.Lane));
        Assert.All(layout.Blocks, b => Assert.Equal(3, b.LaneCount));
    }

    [Theory]
    [InlineData(10, 6)]  // sobota
    [InlineData(11, 7)]  // niedziela – sobota też, żeby kolumny szły po kolei
    [InlineData(9, 5)]   // piątek
    public void Weekend_TylkoZZajeciami(int day, int expectedDays)
    {
        var layout = Week(Item(day, 10, 0, 11, 0));

        Assert.Equal(expectedDays, layout.Days.Count);
        Assert.Equal(day - 5, Assert.Single(layout.Blocks).DayIndex);
    }

    [Fact]
    public void ZajeciaPozaZakresem_RozszerzajaOsDoPelnychGodzin()
    {
        var layout = Week(Item(5, 7, 15, 8, 45), Item(6, 18, 15, 19, 30));

        Assert.Equal((7, 20), (layout.FirstHour, layout.LastHour));
    }

    [Fact]
    public void KoniecORownejGodzinie_BezDodatkowejGodziny()
    {
        var layout = Week(Item(5, 17, 0, 19, 0));

        Assert.Equal(19, layout.LastHour);
    }

    [Fact]
    public void ZajeciaPrzezPolnoc_KoncząSieOPolnocy()
    {
        var item = new TimetableItemViewModel(
            Activity(new DateTime(2026, 10, 5, 23, 0, 0), new DateTime(2026, 10, 6, 1, 0, 0)),
            _localization);

        var layout = Week(item);

        Assert.Equal(24, layout.LastHour);
        Assert.Equal(60.0 / (16 * 60), Assert.Single(layout.Blocks).Height, 6);
    }

    [Fact]
    public void TrybDnia_JednaKolumnaWybranegoDnia()
    {
        var wednesday = new DateOnly(2026, 10, 7);

        var layout = WeekLayout.Arrange(
            Monday,
            [Item(5, 8, 0, 9, 30), Item(7, 10, 0, 11, 30)],
            TimetableViewMode.Day,
            wednesday);

        Assert.Equal(new[] { wednesday }, layout.Days);
        var block = Assert.Single(layout.Blocks);
        Assert.Equal(0, block.DayIndex);
        Assert.Equal(wednesday, block.Item.Day);
    }
}
