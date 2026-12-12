using UsosMobile.Core.Timetable;
using static UsosMobile.Core.Tests.Timetable.CustomTestData;
using static UsosMobile.Core.Tests.Timetable.HideTestData;

namespace UsosMobile.Core.Tests.Timetable;

// Zmiana grupy z dodawaniem brakujących terminów: laboratorium w środy (9.12.2026 10:00) przeniesione na 12:00–13:30.
// Tygodnie: 7.12 nieparzysty, 14.12 parzysty, 21.12 nieparzysty (CustomTestData.Parity).
public class GapFillingTests
{
    private static readonly DateOnly NextMonday = Monday.AddDays(7);

    private static TimetableActivity Lab(DateTime? start = null) => Class("LAB", group: "2", unit: "300", start: start ?? Wednesday10);

    private static ActivityOverride Change(ParityFilter weeks = ParityFilter.Any, bool fillsGaps = true, DateOnly? from = null, DateOnly? until = null) =>
        ActivityOverride.ForGroup(Lab(), new TimeOnly(12, 0), new TimeOnly(13, 30), ActivityLocation.None, null) with
        {
            Id = 1,
            Weeks = weeks,
            FillsGaps = fillsGaps,
            FillFrom = from ?? Wednesday,
            FillUntil = until ?? new DateOnly(2027, 1, 31),
        };

    private static IReadOnlyList<ComposedActivity> Week(DateOnly monday, IEnumerable<TimetableActivity> usos, params ActivityOverride[] overrides) =>
        TimetableComposer.ComposeWeek(monday, usos, [], overrides, [], Parity);

    [Fact]
    public void CoTydzien_TydzienBezZajecUsos_DodanyTerminZeZmiana()
    {
        var change = Change();

        var shown = Assert.Single(Week(NextMonday, [], change));

        Assert.Equal(new DateTime(2026, 12, 16, 12, 0, 0), shown.Activity.Start);
        Assert.Equal(new DateTime(2026, 12, 16, 13, 30, 0), shown.Activity.End);
        Assert.True(shown.Activity.IsModified);
        Assert.Equal(new DateTime(2026, 12, 16, 10, 0, 0), shown.Original.Start);
        Assert.Equal(change, shown.ModifiedBy);
        Assert.Equal(("300", "2"), (shown.Activity.UnitId, shown.Activity.GroupNumber));
    }

    [Fact]
    public void CoTydzien_TydzienZZajeciamiUsos_BezDubla()
    {
        var shown = Assert.Single(Week(Monday, [Lab()], Change()));

        Assert.Equal(new DateTime(2026, 12, 9, 12, 0, 0), shown.Activity.Start);
    }

    [Fact]
    public void InnaGrupaWTygodniu_TerminDodany()
    {
        var other = Class("LAB", group: "3", unit: "300", start: Wednesday10.AddDays(7));

        var week = Week(NextMonday, [other], Change());

        Assert.Equal(2, week.Count);
    }

    [Theory]
    [InlineData(2026, 12, 10, 2027, 1, 31)] // początek po środzie 9.12
    [InlineData(2026, 11, 1, 2026, 12, 8)]  // koniec przed środą 9.12
    public void PozaZakresem_BezTerminu(int fromYear, int fromMonth, int fromDay, int untilYear, int untilMonth, int untilDay)
    {
        var change = Change(from: new DateOnly(fromYear, fromMonth, fromDay), until: new DateOnly(untilYear, untilMonth, untilDay));

        Assert.Empty(Week(Monday, [], change));
    }

    [Fact]
    public void Parzyste_DodawaneTylkoWTygodniachParzystych()
    {
        var change = Change(ParityFilter.Even);

        Assert.Empty(Week(Monday, [], change));
        Assert.Single(Week(NextMonday, [], change));
        Assert.Empty(Week(NextMonday.AddDays(7), [], change));

        // Termin z USOS w tygodniu nieparzystym znika.
        Assert.Empty(Week(Monday, [Lab()], change));
    }

    [Fact]
    public void JakWUsos_BezDodawania()
    {
        Assert.Empty(Week(NextMonday, [], Change(fillsGaps: false)));
    }

    [Fact]
    public void DodanyTermin_UkrywanyRegulaGrupy()
    {
        var rule = HideRule.For(Lab(), HideTarget.Group);

        var shown = Assert.Single(TimetableComposer.ComposeWeek(NextMonday, [], [], [Change()], [rule], Parity));

        Assert.True(shown.IsHidden);
    }

    [Fact]
    public void GapOccurrenceIn_ZmianaJednegoTerminuIPustyZakres()
    {
        Assert.Null(ActivityOverride.ForOccurrence(Lab(), Lab() with { Note = "x" }).GapOccurrenceIn(NextMonday));
        Assert.Equal(new DateTime(2026, 12, 23, 10, 0, 0), Change().GapOccurrenceIn(new DateOnly(2026, 12, 24))?.Start);
    }
}
