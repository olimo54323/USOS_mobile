using UsosMobile.Core.Settings;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Theming;
using UsosMobile.Presentation.Timetable;
using static UsosMobile.Presentation.Tests.Timetable.TimetableTestData;

namespace UsosMobile.Presentation.Tests.Timetable;

public class TimetableItemViewModelTests
{
    private readonly FakeLocalizationService _localization = new();

    [Fact]
    public void Tytul_NazwaPrzedmiotuWBiezacymJezyku()
    {
        var activity = At(2026, 10, 7, 8, 0, 9, 30);

        Assert.Equal("Platforma .NET", new TimetableItemViewModel(activity, _localization).Title);

        _localization.SetLanguage(AppLanguage.English);
        Assert.Equal("Platforma .NET (EN)", new TimetableItemViewModel(activity, _localization).Title);
    }

    [Fact]
    public void Tytul_BezPrzedmiotu_NazwaZajec()
    {
        var activity = At(2026, 10, 7, 8, 0, 9, 30) with { CourseName = null, Name = new LocalizedText("Spotkanie", "Meeting") };

        Assert.Equal("Spotkanie", new TimetableItemViewModel(activity, _localization).Title);
    }

    [Fact]
    public void Opis_JakWUsosweb()
    {
        var item = new TimetableItemViewModel(At(2026, 10, 7, 13, 30, 16, 45, "LAB"), _localization);

        Assert.Equal("LAB, pl:Timetable_Group (427, pl:Timetable_Building)", item.Details);
        Assert.Equal("13:30–16:45", item.TimeRange);
    }

    [Fact]
    public void Opis_BezSaliIBudynku()
    {
        var activity = At(2026, 10, 7, 8, 0, 9, 30) with { RoomNumber = null, BuildingId = null };

        Assert.Equal("WYK, pl:Timetable_Group", new TimetableItemViewModel(activity, _localization).Details);
    }

    [Fact]
    public void Opis_BezTypuIGrupy_SamaSala()
    {
        var activity = At(2026, 10, 7, 8, 0, 9, 30) with { ClassTypeId = null, GroupNumber = null };

        Assert.Equal("427, pl:Timetable_Building", new TimetableItemViewModel(activity, _localization).Details);
    }

    [Fact]
    public void Opis_BezIdentyfikatoraTypu_NazwaTypu()
    {
        var activity = At(2026, 10, 7, 8, 0, 9, 30) with
        {
            ClassTypeId = null,
            ClassTypeName = new LocalizedText("Wykład", "Lecture"),
            GroupNumber = null,
            RoomNumber = null,
            BuildingId = null,
        };

        Assert.Equal("Wykład", new TimetableItemViewModel(activity, _localization).Details);
    }

    [Fact]
    public void Szczegoly_DataTypGrupaMiejsce()
    {
        var activity = At(2026, 10, 7, 13, 30, 16, 45, "LAB") with
        {
            ClassTypeName = new LocalizedText("Laboratorium", "Laboratory"),
            BuildingName = new LocalizedText("Wydział Automatyki", ""),
        };

        var item = new TimetableItemViewModel(activity, _localization);

        Assert.Equal("środa, 7 października", item.DateText);
        Assert.Equal("Laboratorium", item.ClassTypeText);
        Assert.Equal("pl:Timetable_Group", item.GroupText);
        Assert.Equal("427, Wydział Automatyki (BU/0022)", item.LocationText);

        // Pusta nazwa angielska budynku (częste na PolSl) – nazwa polska.
        _localization.SetLanguage(AppLanguage.English);
        var english = new TimetableItemViewModel(activity, _localization);
        Assert.Equal("Wednesday, 7 October", english.DateText);
        Assert.Equal("427, Wydział Automatyki (BU/0022)", english.LocationText);
    }

    [Fact]
    public void Szczegoly_BezNazwTypuIBudynku_Identyfikatory()
    {
        var item = new TimetableItemViewModel(At(2026, 10, 7, 8, 0, 9, 30) with { GroupNumber = null }, _localization);

        Assert.Equal("WYK", item.ClassTypeText);
        Assert.Equal("", item.GroupText);
        Assert.Equal("427, pl:Timetable_Building", item.LocationText);
    }

    [Theory]
    [InlineData("https://usosweb.polsl.pl/zajecia/100", true)]
    [InlineData("http://usosweb.polsl.pl/zajecia/100", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("nie adres", false)]
    [InlineData(null, false)]
    public void Adres_TylkoHttps(string? url, bool expected)
    {
        var item = new TimetableItemViewModel(At(2026, 10, 7, 8, 0, 9, 30) with { Url = url }, _localization);

        Assert.Equal(expected, item.HasUrl);
        Assert.Equal(expected ? new Uri(url!) : null, item.Url);
    }

    [Fact]
    public void Diagnostyka_SuroweWartosciZUsos()
    {
        var activity = At(2026, 10, 7, 8, 0, 9, 30, "LAB") with { Frequency = ActivityFrequency.EveryFortnightOdd, RoomId = "55" };

        var text = new TimetableItemViewModel(activity, _localization).DiagnosticText;

        Assert.Equal("ClassGroup · type=LAB · EveryFortnightOdd · unit=100 · group=1 · room=55", text);
    }

    [Theory]
    [InlineData("WYK", ColorRole.ClassLecture)]
    [InlineData("LAB", ColorRole.ClassLab)]
    [InlineData("LEKT", ColorRole.ClassExercise)]
    [InlineData("PROJ", ColorRole.ClassSeminar)]
    [InlineData("XYZ", ColorRole.ClassOther)]
    public void Kolor_ZTypuZajec(string classTypeId, ColorRole expected)
    {
        var item = new TimetableItemViewModel(At(2026, 10, 7, 8, 0, 9, 30, classTypeId), _localization);

        Assert.Equal(expected, item.ColorRole);
    }

    private static TimetableActivity Custom(CustomActivityType type, ActivityLocation location, string? note = null) =>
        new CustomActivity(new LocalizedText("Spotkanie koła", "Club meeting"), type, new RecurrenceRule(RepeatKind.Once, new DateOnly(2026, 10, 7)), new TimeOnly(18, 0), new TimeOnly(19, 0))
        {
            Id = 5,
            Location = location,
            Note = note,
        }.ToActivity(new DateOnly(2026, 10, 7));

    [Fact]
    public void ZajeciaWlasne_ZdalnieZLinkiem()
    {
        var item = new TimetableItemViewModel(
            Custom(CustomActivityType.Meeting, new ActivityLocation(LocationKind.Remote) { Text = "https://teams.example/k" }, "Agenda w mailu"),
            _localization);

        Assert.True(item.IsCustom);
        Assert.False(item.CanModify);
        Assert.True(item.HasMarker);
        Assert.Equal("Spotkanie koła", item.Title);
        Assert.Equal("pl:Timetable_CustomType_Meeting, pl:Timetable_Remote", item.Details);
        Assert.Equal("pl:Timetable_Remote: https://teams.example/k", item.LocationText);
        Assert.Equal(new Uri("https://teams.example/k"), item.RemoteUrl);
        Assert.Equal("Agenda w mailu", item.NoteText);
        Assert.True(item.HasNote);
    }

    [Fact]
    public void ZajeciaWlasne_ZdalnieBezLinku_InneMiejsce()
    {
        var remote = new TimetableItemViewModel(Custom(CustomActivityType.Meeting, new ActivityLocation(LocationKind.Remote) { Text = "Discord koła" }), _localization);
        var other = new TimetableItemViewModel(Custom(CustomActivityType.Meeting, new ActivityLocation(LocationKind.Other) { Text = "Biblioteka" }), _localization);

        Assert.False(remote.HasRemoteUrl);
        Assert.Equal("Biblioteka", other.LocationText);
        Assert.Equal("pl:Timetable_CustomType_Meeting, Biblioteka", other.Details);
        Assert.False(other.HasNote);
    }

    [Theory]
    [InlineData(CustomActivityType.Lecture, ColorRole.ClassLecture)]
    [InlineData(CustomActivityType.Lab, ColorRole.ClassLab)]
    [InlineData(CustomActivityType.Test, ColorRole.ClassOther)]
    [InlineData(CustomActivityType.Exam, ColorRole.ClassOther)]
    public void ZajeciaWlasne_KolorZTypu(CustomActivityType type, ColorRole expected)
    {
        var item = new TimetableItemViewModel(Custom(type, ActivityLocation.None), _localization);

        Assert.Equal(expected, item.ColorRole);
    }

    [Fact]
    public void ZmienioneZajecia_OryginalIZnacznik()
    {
        var original = At(2026, 10, 7, 8, 0, 9, 30);
        var change = ActivityOverride.ForOccurrence(original, original with { Note = "Sala 334" }) with { Id = 3 };
        var shown = change.Apply(original);

        var item = new TimetableItemViewModel(shown, _localization, original: original, modifiedBy: change);

        Assert.True(item.IsModified);
        Assert.True(item.HasMarker);
        Assert.True(item.CanModify);
        Assert.Same(original, item.Original);
        Assert.Equal("Sala 334", item.NoteText);
    }
}
