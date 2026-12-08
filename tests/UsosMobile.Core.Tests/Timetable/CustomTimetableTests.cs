using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using static UsosMobile.Core.Tests.Timetable.CustomTestData;
using static UsosMobile.Core.Tests.Timetable.HideTestData;

namespace UsosMobile.Core.Tests.Timetable;

// Powtarzanie, zajęcia własne, miejsce, zmiany terminów i składanie tygodnia – czysta logika bez bazy.
public class CustomTimetableTests
{
    private static readonly DateOnly NextMonday = Monday.AddDays(7);

    [Fact]
    public void Jednorazowe_TylkoWTygodniuSwojegoDnia()
    {
        var rule = new RecurrenceRule(RepeatKind.Once, Wednesday);

        Assert.Equal(new[] { Wednesday }, rule.OccurrencesIn(Monday, Parity));
        Assert.Empty(rule.OccurrencesIn(NextMonday, Parity));
        Assert.Empty(rule.OccurrencesIn(Monday.AddDays(-7), Parity));
    }

    [Fact]
    public void CoTydzien_TenSamDzienTygodnia_OdPierwszegoDoKonca()
    {
        var rule = new RecurrenceRule(RepeatKind.Weekly, Wednesday, Wednesday.AddDays(14));

        Assert.Empty(rule.OccurrencesIn(Monday.AddDays(-7), Parity));
        Assert.Equal(new[] { Wednesday }, rule.OccurrencesIn(Monday, Parity));
        Assert.Equal(new[] { Wednesday.AddDays(7) }, rule.OccurrencesIn(NextMonday, Parity));
        Assert.Equal(new[] { Wednesday.AddDays(14) }, rule.OccurrencesIn(NextMonday.AddDays(7), Parity));
        Assert.Empty(rule.OccurrencesIn(NextMonday.AddDays(14), Parity));
    }

    [Fact]
    public void CoTydzien_BezKonca_DzialaDalej()
    {
        var rule = new RecurrenceRule(RepeatKind.Weekly, Wednesday);

        Assert.Single(rule.OccurrencesIn(Monday.AddDays(70), Parity));
    }

    [Theory]
    [InlineData(RepeatKind.OddWeeks, 0, true)]
    [InlineData(RepeatKind.OddWeeks, 7, false)]
    [InlineData(RepeatKind.OddWeeks, 14, true)]
    [InlineData(RepeatKind.EvenWeeks, 0, false)]
    [InlineData(RepeatKind.EvenWeeks, 7, true)]
    public void Parzystosc_WedlugTygodnia(RepeatKind repeat, int daysFromMonday, bool expected)
    {
        var rule = new RecurrenceRule(repeat, Monday);

        Assert.Equal(expected, rule.OccurrencesIn(Monday.AddDays(daysFromMonday), Parity).Any());
    }

    [Fact]
    public void ZajeciaWlasne_TerminZPolamiZajec()
    {
        var custom = Consultation() with
        {
            CourseId = "OR2",
            Title = new LocalizedText("Obliczenia równoległe II", "Parallel computing II"),
            Location = new ActivityLocation(LocationKind.Remote) { Text = "https://meet.example/abc" },
            Note = "  pytania do projektu ",
        };

        var activity = Assert.Single(custom.ExpandWeek(Monday, Parity));

        Assert.Equal(ActivityKind.Custom, activity.Kind);
        Assert.Equal((new DateTime(2026, 12, 9, 12, 0, 0), new DateTime(2026, 12, 9, 13, 0, 0)), (activity.Start, activity.End));
        Assert.Equal((5L, CustomActivityType.Consultation), (activity.CustomActivityId, activity.CustomType));
        Assert.Equal("Obliczenia równoległe II", activity.CourseName?.Pl);
        Assert.Equal((LocationKind.Remote, "https://meet.example/abc"), (activity.LocationKind, activity.LocationText));
        Assert.Equal("pytania do projektu", activity.Note);
        Assert.Null(activity.RoomNumber);
    }

    [Fact]
    public void ZajeciaWlasne_WlasnyTytul_BezPrzedmiotu()
    {
        var activity = Assert.Single(Consultation().ExpandWeek(Monday, Parity));

        Assert.Null(activity.CourseId);
        Assert.Null(activity.CourseName);
        Assert.Equal("Konsultacje", activity.Name.Pl);
    }

    [Fact]
    public void Miejsce_Sala_ZapisIOdczyt()
    {
        var room = new ActivityLocation(LocationKind.Room)
        {
            BuildingId = "BU/0022",
            BuildingName = new LocalizedText("Budynek AEI", ""),
            RoomId = "1",
            RoomNumber = " 334 ",
        };

        var activity = room.ApplyTo(Class() with { LocationText = "stare" });

        Assert.Equal(("BU/0022", "334", "1"), (activity.BuildingId, activity.RoomNumber, activity.RoomId));
        Assert.Null(activity.LocationText);
        Assert.Equal(room with { RoomNumber = "334" }, ActivityLocation.Of(activity));
    }

    [Fact]
    public void Miejsce_Zdalnie_CzysciSale()
    {
        var activity = new ActivityLocation(LocationKind.Remote).ApplyTo(Class() with { BuildingId = "BU/1", RoomNumber = "1", RoomId = "9" });

        Assert.Equal(LocationKind.Remote, activity.LocationKind);
        Assert.Null(activity.LocationText);
        Assert.Null(activity.BuildingId);
        Assert.Null(activity.RoomNumber);
        Assert.Null(activity.RoomId);
    }

    [Fact]
    public void Zmiana_JedenTermin_PasujeTylkoDoNiego()
    {
        var original = Class();
        var change = ActivityOverride.ForOccurrence(original, original with { Start = Wednesday10.AddDays(1) });

        Assert.True(change.Matches(original));
        Assert.True(change.Matches(original with { Kind = ActivityKind.ClassGroupConfirmed }));
        Assert.False(change.Matches(original with { Start = Wednesday10.AddDays(7) }));
        Assert.True(change.Apply(original).IsModified);
        Assert.Equal(Wednesday10.AddDays(1), change.Apply(original).Start);
    }

    [Fact]
    public void Zmiana_Grupy_GodzinyMiejsceINotatka_WTymSamymDniu()
    {
        var change = ActivityOverride.ForGroup(Class(), new TimeOnly(12, 15), new TimeOnly(13, 45), new ActivityLocation(LocationKind.Other) { Text = "Aula" }, " przeniesione ");
        var nextWeek = Class(start: Wednesday10.AddDays(7));

        var changed = change.Apply(nextWeek);

        Assert.True(change.Matches(nextWeek));
        Assert.False(change.Matches(Class(group: "2")));
        Assert.Equal((new DateTime(2026, 12, 16, 12, 15, 0), new DateTime(2026, 12, 16, 13, 45, 0)), (changed.Start, changed.End));
        Assert.Equal((LocationKind.Other, "Aula", "przeniesione"), (changed.LocationKind, changed.LocationText, changed.Note));
        Assert.True(changed.IsModified);
    }

    [Fact]
    public void Zmiana_Grupy_TylkoDlaZajecGrupy()
    {
        var meeting = Meeting(Wednesday10);

        Assert.False(ActivityOverride.CanApplyToGroup(meeting));
        Assert.Throws<ArgumentException>(() => ActivityOverride.ForGroup(meeting, new TimeOnly(9, 0), new TimeOnly(10, 0), ActivityLocation.None, null));
        Assert.False(ActivityOverride.ForGroup(Class(), new TimeOnly(9, 0), new TimeOnly(10, 0), ActivityLocation.None, null).Matches(meeting));
    }

    [Fact]
    public void Tydzien_UsosIWlasne_WKolejnosciRozpoczecia()
    {
        var composed = TimetableComposer.ComposeWeek(Monday, [Class(start: Wednesday10.AddHours(4))], [Consultation()], [], [], Parity);

        Assert.Equal(new[] { ActivityKind.Custom, ActivityKind.ClassGroup }, composed.Select(c => c.Activity.Kind));
        Assert.All(composed, c => Assert.Null(c.ModifiedBy));
    }

    [Fact]
    public void Tydzien_PrzeniesionyTermin_ZnikaIPojawiaSieWNowymDniu()
    {
        var original = Class();
        var moved = ActivityOverride.ForOccurrence(original, original with { Start = Wednesday10.AddDays(7), End = Wednesday10.AddDays(7).AddMinutes(90) }) with { Id = 3 };

        var thisWeek = TimetableComposer.ComposeWeek(Monday, [original], [], [moved], [], Parity);
        var nextWeek = TimetableComposer.ComposeWeek(NextMonday, [Class(start: Wednesday10.AddDays(7), group: "2")], [], [moved], [], Parity);

        Assert.Empty(thisWeek);
        Assert.Equal(2, nextWeek.Count);
        var shown = Assert.Single(nextWeek, c => c.Activity.GroupNumber == "1");
        Assert.True(shown.Activity.IsModified);
        Assert.Same(moved, shown.ModifiedBy);
        Assert.Equal(Wednesday10, shown.Original.Start);
    }

    [Fact]
    public void Tydzien_ZmianaGrupy_IZmianaTerminu_TerminWygrywa()
    {
        var original = Class();
        var group = ActivityOverride.ForGroup(original, new TimeOnly(8, 0), new TimeOnly(9, 30), ActivityLocation.None, null) with { Id = 1 };
        var single = ActivityOverride.ForOccurrence(original, original with { Note = "tylko ten" }) with { Id = 2 };

        var composed = Assert.Single(TimetableComposer.ComposeWeek(Monday, [original], [], [group, single], [], Parity));

        Assert.Equal("tylko ten", composed.Activity.Note);
        Assert.Same(single, composed.ModifiedBy);
    }

    [Fact]
    public void Tydzien_ZmianaGrupyCoDwaTygodnieParzyste_TerminyWInnychTygodniachZnikaja()
    {
        // W USOS co tydzień, naprawdę tylko w tygodnie parzyste (7.12 nieparzysty, 14.12 parzysty).
        var original = Class();
        var group = ActivityOverride.ForGroup(original, new TimeOnly(10, 0), new TimeOnly(11, 30), ActivityLocation.None, null) with
        {
            Id = 1,
            Weeks = ParityFilter.Even,
        };

        Assert.Empty(TimetableComposer.ComposeWeek(Monday, [original], [], [group], [], Parity));
        var even = Assert.Single(TimetableComposer.ComposeWeek(NextMonday, [Class(start: Wednesday10.AddDays(7))], [], [group], [], Parity));
        Assert.Same(group, even.ModifiedBy);

        Assert.True(group.TakesPlaceIn(WeekParity.Even));
        Assert.False(group.TakesPlaceIn(WeekParity.Odd));
        Assert.True((group with { Weeks = ParityFilter.Any }).TakesPlaceIn(WeekParity.Odd));
    }

    [Fact]
    public void Tydzien_RegulyUkryciaNaZajeciachWlasnych()
    {
        var weekly = Consultation(RepeatKind.Weekly);
        var rule = HideRule.For(weekly.ToActivity(Wednesday), HideTarget.Custom) with { Parity = ParityFilter.Even };

        var odd = Assert.Single(TimetableComposer.ComposeWeek(Monday, [], [weekly], [], [rule], Parity));
        var even = Assert.Single(TimetableComposer.ComposeWeek(NextMonday, [], [weekly], [], [rule], Parity));

        Assert.False(odd.IsHidden);
        Assert.True(even.IsHidden);
    }

    [Fact]
    public void RegulaZajecWlasnych_ZakresyIDopasowanie()
    {
        var activity = Consultation().ToActivity(Wednesday);
        var occurrence = HideRule.For(activity, HideTarget.Occurrence);

        Assert.Equal(new[] { HideTarget.Occurrence, HideTarget.Custom }, HideRule.TargetsFor(activity));
        Assert.True(occurrence.IsUserAdded);
        Assert.True(occurrence.Matches(activity, WeekParity.Odd));
        Assert.False(occurrence.Matches(Consultation(id: 6).ToActivity(Wednesday), WeekParity.Odd));
        Assert.False(occurrence.Matches(activity with { Start = activity.Start.AddDays(7) }, WeekParity.Odd));
    }

    [Fact]
    public void RegulaZajecUsos_NiePasujeDoZajecWlasnych()
    {
        var meeting = Meeting(new DateTime(2026, 12, 9, 12, 0, 0), "Konsultacje");
        var rule = HideRule.For(meeting, HideTarget.Occurrence);

        Assert.False(rule.IsUserAdded);
        Assert.True(rule.Matches(meeting, WeekParity.Odd));
        Assert.False(rule.Matches(Consultation().ToActivity(Wednesday), WeekParity.Odd));
    }
}
