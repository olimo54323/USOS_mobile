using UsosMobile.Core.Settings;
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
}
