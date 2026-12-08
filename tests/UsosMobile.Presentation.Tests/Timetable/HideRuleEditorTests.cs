using UsosMobile.Core.Settings;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Timetable;
using static UsosMobile.Presentation.Tests.Timetable.TimetableTestData;

namespace UsosMobile.Presentation.Tests.Timetable;

public class HideRuleEditorTests
{
    // Laboratorium w czwartek 15.10.2026, „dziś” = środa 7.10.2026.
    private static readonly DateOnly Today = new(2026, 10, 7);

    private readonly FakeLocalizationService _localization = new();

    private static TimetableActivity Lab() =>
        At(2026, 10, 15, 12, 0, 13, 30, "LAB") with { ClassTypeName = new LocalizedText("Laboratorium", "Laboratory") };

    private HideRuleEditor Editor(TimetableActivity activity, Func<HideRule, int>? count = null) =>
        new(activity, _localization, Today, count ?? (_ => 0));

    [Fact]
    public void Domyslnie_TeZajecia_OdDzisDoKoncaSemestru()
    {
        var editor = Editor(Lab());

        Assert.Equal(HideWhen.Occurrence, editor.When);
        Assert.False(editor.IsRange);
        Assert.True(editor.CanChooseRange);
        Assert.Equal("Platforma .NET", editor.Title);
        Assert.Equal(Today.ToDateTime(TimeOnly.MinValue), editor.FromDate);
        Assert.Equal(SemesterCalendar.For(Today).LastDay.ToDateTime(TimeOnly.MinValue), editor.ToDate);
        Assert.True(editor.WhenOptions[0].IsSelected);
        Assert.True(editor.TargetOptions[0].IsSelected);
        Assert.True(editor.ParityOptions[0].IsSelected);
        Assert.Equal(HideTarget.Occurrence, editor.Build().Target);
    }

    [Fact]
    public void ZajeciaWPrzeszlosci_PoczatekOdDniaZajec()
    {
        var past = At(2026, 10, 1, 10, 0, 11, 30);

        var editor = Editor(past);

        Assert.Equal(new DateTime(2026, 10, 1), editor.FromDate);
    }

    [Fact]
    public void OpcjeCo_GrupaTypPrzedmiot_ZNazwaTypuZajec()
    {
        _localization.Texts["Timetable_HideTarget_Group"] = "{0} {1}";
        _localization.Texts["Timetable_HideTarget_ClassType"] = "typ {0}";

        var editor = Editor(Lab());

        Assert.Equal(
            new[] { "Laboratorium 1", "typ Laboratorium", "pl:Timetable_HideTarget_Course" },
            editor.TargetOptions.Select(o => o.Title));
    }

    [Fact]
    public void Spotkanie_TylkoTeZajecia()
    {
        var meeting = new TimetableActivity(
            ActivityKind.Meeting, new DateTime(2026, 10, 8, 16, 0, 0), new DateTime(2026, 10, 8, 17, 0, 0), new LocalizedText("Zebranie", "Meeting"));

        var editor = Editor(meeting);
        editor.WhenOptions[1].IsSelected = true;

        Assert.False(editor.CanChooseRange);
        Assert.Empty(editor.TargetOptions);
        Assert.Equal("Zebranie", editor.Title);
        Assert.Equal(HideTarget.Occurrence, editor.Build().Target);
    }

    [Fact]
    public void OdDnia_RegulaBezKonca()
    {
        var editor = Editor(Lab());
        editor.WhenOptions[1].IsSelected = true;
        editor.TargetOptions[2].IsSelected = true;

        var rule = editor.Build();

        Assert.True(editor.IsRange);
        Assert.False(editor.IsToVisible);
        Assert.Equal((HideTarget.Course, (DateOnly?)Today, (DateOnly?)null, ParityFilter.Any), (rule.Target, rule.From, rule.To, rule.Parity));
        Assert.Equal("RIA-2-PNET", rule.CourseId);
    }

    [Fact]
    public void OdDo_ZParzystoscia()
    {
        var editor = Editor(Lab());
        editor.WhenOptions[2].IsSelected = true;
        editor.TargetOptions[1].IsSelected = true;
        editor.ParityOptions[1].IsSelected = true;
        editor.FromDate = new DateTime(2026, 10, 12, 15, 30, 0);
        editor.ToDate = new DateTime(2026, 12, 20);

        var rule = editor.Build();

        Assert.True(editor.IsToVisible);
        Assert.Equal(
            (HideTarget.ClassType, (DateOnly?)new DateOnly(2026, 10, 12), (DateOnly?)new DateOnly(2026, 12, 20), ParityFilter.Odd),
            (rule.Target, rule.From, rule.To, rule.Parity));
        Assert.Equal(("RIA-2-PNET", "LAB"), (rule.CourseId, rule.ClassTypeId));
        Assert.True(editor.ParityOptions[1].IsSelected);
        Assert.False(editor.ParityOptions[0].IsSelected);
    }

    [Fact]
    public void OdDo_KoniecPrzedPoczatkiem_NieDaSieZatwierdzic()
    {
        var editor = Editor(Lab(), _ => 3);
        editor.WhenOptions[2].IsSelected = true;

        editor.ToDate = new DateTime(2026, 10, 6);

        Assert.False(editor.CanConfirm);
        Assert.Equal("pl:Timetable_HideInvalidDates", editor.PreviewText);

        editor.WhenOptions[1].IsSelected = true;   // bez końca – data końcowa nie ma znaczenia
        Assert.True(editor.CanConfirm);
    }

    [Fact]
    public void Podglad_LiczyWedlugBiezacejReguly_IOdswiezaSiePoZmianie()
    {
        _localization.Texts["Timetable_HidePreview"] = "{0}";
        var editor = Editor(Lab(), rule => rule.Target == HideTarget.Occurrence ? 1 : 4);
        var changed = new List<string?>();
        editor.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.Equal("1", editor.PreviewText);

        editor.WhenOptions[1].IsSelected = true;

        Assert.Equal("4", editor.PreviewText);
        Assert.Contains(nameof(HideRuleEditor.PreviewText), changed);
    }
}

public class HideRuleDescriberTests
{
    private readonly FakeLocalizationService _localization = new();

    private static readonly TimetableActivity Lab =
        At(2026, 12, 9, 10, 15, 11, 45, "LAB") with
        {
            ClassTypeName = new LocalizedText("Laboratorium", "Laboratory"),
            GroupNumber = "8",
        };

    public HideRuleDescriberTests()
    {
        _localization.Texts["Timetable_HideWhat_Occurrence"] = "{0} – {1}";
        _localization.Texts["Timetable_HideWhat_Group"] = "{0} – {1}, grupa {2}";
        _localization.Texts["Timetable_HideWhat_ClassType"] = "{0} – {1}";
        _localization.Texts["Timetable_HideWhat_Course"] = "{0}";
        _localization.Texts["Timetable_HideWhen_From"] = "od {0}";
        _localization.Texts["Timetable_HideWhen_FromTo"] = "{0}–{1}";
        _localization.Texts["Timetable_HideParity_Odd"] = "nieparzyste";
        _localization.Texts["Timetable_HideParity_Even"] = "parzyste";
    }

    [Fact]
    public void TeZajecia_DataIGodzina()
    {
        var rule = HideRule.For(Lab, HideTarget.Occurrence);

        Assert.Equal("Platforma .NET – 9 gru, 10:15", HideRuleDescriber.Describe(rule, _localization));
    }

    [Fact]
    public void Grupa_OdDnia()
    {
        var rule = HideRule.For(Lab, HideTarget.Group) with { From = new DateOnly(2026, 12, 9) };

        Assert.Equal("Platforma .NET – Laboratorium, grupa 8, od 9 gru", HideRuleDescriber.Describe(rule, _localization));
    }

    [Fact]
    public void TypZajec_OdDo_Parzyste()
    {
        var rule = HideRule.For(Lab, HideTarget.ClassType) with
        {
            From = new DateOnly(2026, 12, 15),
            To = new DateOnly(2027, 1, 31),
            Parity = ParityFilter.Even,
        };

        Assert.Equal("Platforma .NET – Laboratorium, 15 gru–31 sty, parzyste", HideRuleDescriber.Describe(rule, _localization));
    }

    [Fact]
    public void Przedmiot_PoAngielsku()
    {
        _localization.SetLanguage(AppLanguage.English);
        var rule = HideRule.For(Lab, HideTarget.Course) with { From = new DateOnly(2026, 12, 9), Parity = ParityFilter.Odd };

        Assert.Equal("Platforma .NET (EN), od 9 Dec, nieparzyste", HideRuleDescriber.Describe(rule, _localization));
    }
}
