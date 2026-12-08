using UsosMobile.Core.Timetable;
using static UsosMobile.Core.Tests.Timetable.HideTestData;

namespace UsosMobile.Core.Tests.Timetable;

public class HideRuleTests
{
    [Fact]
    public void Zakresy_ZajeciaGrupy_Wszystkie_SpotkanieTylkoTermin()
    {
        Assert.Equal(
            new[] { HideTarget.Occurrence, HideTarget.Group, HideTarget.ClassType, HideTarget.Course },
            HideRule.TargetsFor(Class()));
        Assert.Equal(new[] { HideTarget.Occurrence }, HideRule.TargetsFor(Meeting(Wednesday10)));
        Assert.Equal(new[] { HideTarget.Occurrence }, HideRule.TargetsFor(Class(kind: ActivityKind.Exam)));
        Assert.DoesNotContain(HideTarget.Group, HideRule.TargetsFor(Class() with { UnitId = null }));
    }

    [Fact]
    public void For_NiedostepnyZakres_Wyjatek()
    {
        Assert.Throws<ArgumentException>(() => HideRule.For(Meeting(Wednesday10), HideTarget.Course));
    }

    [Fact]
    public void TypZajec_WykladUkryty_LaboratoriumTegoPrzedmiotuZostaje()
    {
        var rule = HideRule.For(Class("WYK"), HideTarget.ClassType);

        Assert.True(rule.Matches(Class("WYK", start: Wednesday10.AddDays(7)), WeekParity.Odd));
        Assert.False(rule.Matches(Class("LAB", group: "3", unit: "201"), WeekParity.Odd));
        Assert.False(rule.Matches(Class("WYK", course: "INNY"), WeekParity.Odd));
    }

    [Fact]
    public void Grupa_TaSamaJednostkaIGrupa_TakzeClassgroup2()
    {
        var rule = HideRule.For(Class("LAB", group: "1", unit: "201"), HideTarget.Group);

        Assert.True(rule.Matches(Class("LAB", group: "1", unit: "201", start: Wednesday10.AddDays(14)), WeekParity.Even));
        Assert.True(rule.Matches(Class("LAB", group: "1", unit: "201", kind: ActivityKind.ClassGroupConfirmed), WeekParity.Even));
        Assert.False(rule.Matches(Class("LAB", group: "2", unit: "201"), WeekParity.Even));
    }

    [Fact]
    public void Przedmiot_WszystkieZajeciaGrup_AleNieEgzamin()
    {
        var rule = HideRule.For(Class(), HideTarget.Course);

        Assert.True(rule.Matches(Class("LAB", unit: "201"), WeekParity.Odd));
        Assert.True(rule.Matches(Class("LEKT", kind: ActivityKind.ClassGroupConfirmed), WeekParity.Odd));
        Assert.False(rule.Matches(Class(kind: ActivityKind.Exam), WeekParity.Odd));
    }

    [Fact]
    public void Termin_TylkoTenPoczatek_IClassgroup2TegoSamegoTerminu()
    {
        var rule = HideRule.For(Class(), HideTarget.Occurrence);

        Assert.True(rule.Matches(Class(), WeekParity.Odd));
        Assert.True(rule.Matches(Class(kind: ActivityKind.ClassGroupConfirmed), WeekParity.Odd));
        Assert.False(rule.Matches(Class(start: Wednesday10.AddDays(7)), WeekParity.Odd));
        Assert.False(rule.Matches(Class(group: "2"), WeekParity.Odd));
    }

    [Fact]
    public void Termin_SpotkanieBezPrzedmiotu_PoNazwieIPoczatku()
    {
        var rule = HideRule.For(Meeting(Wednesday10), HideTarget.Occurrence);

        Assert.True(rule.Matches(Meeting(Wednesday10), WeekParity.Odd));
        Assert.False(rule.Matches(Meeting(Wednesday10, "Zebranie"), WeekParity.Odd));
        Assert.False(rule.Matches(Meeting(Wednesday10.AddDays(1)), WeekParity.Odd));
    }

    [Fact]
    public void Daty_GraniceWlacznie_BrakKoncaToBezKonca()
    {
        var fromTo = HideRule.For(Class(), HideTarget.ClassType) with { From = new DateOnly(2026, 12, 9), To = new DateOnly(2026, 12, 16) };
        var fromOnly = fromTo with { To = null };

        Assert.True(fromTo.Matches(Class(), WeekParity.Odd));                                  // pierwszy dzień
        Assert.True(fromTo.Matches(Class(start: Wednesday10.AddDays(7)), WeekParity.Odd));     // ostatni dzień
        Assert.False(fromTo.Matches(Class(start: Wednesday10.AddDays(-1)), WeekParity.Odd));   // dzień przed
        Assert.False(fromTo.Matches(Class(start: Wednesday10.AddDays(8)), WeekParity.Odd));    // dzień po
        Assert.True(fromOnly.Matches(Class(start: Wednesday10.AddDays(200)), WeekParity.Odd)); // bez końca
        Assert.False(fromOnly.Matches(Class(start: Wednesday10.AddDays(-7)), WeekParity.Odd));
    }

    [Theory]
    [InlineData(ParityFilter.Any, WeekParity.Odd, true)]
    [InlineData(ParityFilter.Any, WeekParity.Even, true)]
    [InlineData(ParityFilter.Odd, WeekParity.Odd, true)]
    [InlineData(ParityFilter.Odd, WeekParity.Even, false)]
    [InlineData(ParityFilter.Even, WeekParity.Even, true)]
    [InlineData(ParityFilter.Even, WeekParity.Odd, false)]
    public void Parzystosc_TylkoWybraneTygodnie(ParityFilter filter, WeekParity week, bool expected)
    {
        var rule = HideRule.For(Class(), HideTarget.Group) with { Parity = filter };

        Assert.Equal(expected, rule.Matches(Class(), week));
    }

    [Fact]
    public void For_ZapamietujeNazwyDoOpisu()
    {
        var rule = HideRule.For(Class("LAB", unit: "201"), HideTarget.ClassType);

        Assert.Equal("Obliczenia równoległe II", rule.Title.Pl);
        Assert.Equal("Laboratory", rule.ClassTypeName!.En);
        Assert.Null(rule.UnitId);
    }

    [Fact]
    public void Composer_OznaczaUkryteBezUsuwania_ZParzystosciaDnia()
    {
        var lecture = Class("WYK");
        var lab = Class("LAB", unit: "201");
        var nextLecture = Class("WYK", start: Wednesday10.AddDays(7));
        var oddOnly = HideRule.For(lecture, HideTarget.ClassType) with { Parity = ParityFilter.Odd };

        // Tydzień 9.12 nieparzysty, 16.12 parzysty.
        var composed = TimetableComposer.Compose(
            [lecture, lab, nextLecture],
            [oddOnly],
            day => day < new DateOnly(2026, 12, 14) ? WeekParity.Odd : WeekParity.Even);

        Assert.Equal(new[] { true, false, false }, composed.Select(c => c.IsHidden));
        Assert.Same(lecture, composed[0].Activity);
        Assert.Equal(oddOnly, composed[0].HiddenBy);
    }

    [Fact]
    public void Composer_BezRegul_NicUkrytego()
    {
        var composed = TimetableComposer.Compose([Class(), Meeting(Wednesday10)], [], _ => throw new InvalidOperationException("Niepotrzebne."));

        Assert.All(composed, c => Assert.False(c.IsHidden));
    }
}
